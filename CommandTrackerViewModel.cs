using Rhino;
using Rhino.Collections;
using Rhino.Commands;
using Rhino.FileIO;
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CommandTracker
{
  /// <summary>
  /// CommandTrackerViewModel
  /// </summary>
  public class CommandTrackerViewModel
  {
    private const int MAJOR = 1;
    private const int MINOR = 1;
    private ArchivableDictionary m_command_dictionary;
    private ArchivableDictionary m_save_history;
    private string m_pending_save_key;
    private DateTime m_pending_save_time;

    private static bool g_events_hooked;

    /// <summary>
    /// Constructor
    /// </summary>
    public CommandTrackerViewModel(uint documentSerialNumber)
    {
      DocumentSerialNumber = documentSerialNumber;
    }

    /// <summary>
    /// This view model's document serial number
    /// </summary>
    public uint DocumentSerialNumber { get; private set; }

    /// <summary>
    /// This view model's document
    /// </summary>
    public RhinoDoc Document => RhinoDoc.FromRuntimeSerialNumber(DocumentSerialNumber);

    /// <summary>
    /// Get the command dictionary
    /// </summary>
    private ArchivableDictionary CommandDictionary
    {
      get
      {
        if (null == m_command_dictionary)
          m_command_dictionary = new ArchivableDictionary();
        return m_command_dictionary;
      }
      set
      {
        if (null == m_command_dictionary)
          m_command_dictionary = new ArchivableDictionary();
        if (null != value)
          m_command_dictionary = value.Clone();
        else
          m_command_dictionary.Clear();
      }
    }

    /// <summary>
    /// Get the save dictionary
    /// </summary>
    private ArchivableDictionary SaveDictionary
    {
      get
      {
        if (null == m_save_history)
          m_save_history = new ArchivableDictionary();
        return m_save_history;
      }
      set
      {
        if (null == m_save_history)
          m_save_history = new ArchivableDictionary();
        if (null != value)
          m_save_history = value.Clone();
        else
          m_save_history.Clear();
      }
    }

    /// <summary>
    /// Returns the number of commands logged in the command dictionary
    /// </summary>
    public int CommandCount => CommandDictionary.Count;

    /// <summary>
    /// Returns the number of saves logged in the save dictionary
    /// </summary>
    public int SaveCount => SaveDictionary.Count;

    /// <summary>
    /// Clears both command and save history
    /// </summary>
    public void ClearAllHistory()
    {
      bool modified = CommandCount > 0 || SaveCount > 0;
      CommandDictionary.Clear();
      SaveDictionary.Clear();
      if (modified)
        SetDocumentModified();
    }

    /// <summary>
    /// Clears save history
    /// </summary>
    public void ClearSaveHistory()
    {
      bool modified = SaveCount > 0;
      SaveDictionary.Clear();
      if (modified)
        SetDocumentModified();
    }

    /// <summary>
    /// Flags the document as modified so the cleared history is saved
    /// </summary>
    private void SetDocumentModified()
    {
      RhinoDoc doc = Document;
      if (null != doc)
        doc.Modified = true;
    }

    /// <summary>
    /// Generates a text report
    /// </summary>
    public bool Report(out string message)
    {
      message = null;

      RhinoDoc doc = Document;
      ArchivableDictionary commands = CommandDictionary;
      if (null == doc || 0 == commands.Count)
        return false;

      StringBuilder sb = new StringBuilder();
      sb.Append("Summary information:\n");

      string path = doc.Path;
      if (string.IsNullOrEmpty(path))
      {
        sb.AppendFormat("\t{0}\n", "<unnamed>");
      }
      else
      {
        sb.AppendFormat("\t{0}\n", path);
        if (File3dm.ReadRevisionHistory(path, out string creator, out string editor, out int revision, out DateTime createDate, out DateTime editDate))
        {
          sb.AppendFormat("\tCreated by:  {0}\n", creator);
          sb.AppendFormat("\tCreated on:  {0}\n", createDate.ToLongDateString());
          sb.AppendFormat("\tLast saved by:  {0}\n", editor);
          sb.AppendFormat("\tLast saved on:  {0}\n", editDate.ToLongDateString());
          sb.AppendFormat("\tRevision number:  {0}\n", revision);
        }
      }

      string[] keys = commands.Keys;
      Array.Sort(keys);

      sb.Append("\nCommand history:\n");
      foreach (string k in keys)
      {
        if (commands.TryGetInteger(k, out int value))
          sb.Append($"\t{k} ({value})\n");
      }

      ArchivableDictionary saves = SaveDictionary;
      if (saves.Count > 0)
      {
        keys = saves.Keys;
        Array.Sort(keys);
        sb.Append("\nSave history:\n");
        foreach (string k in keys)
        {
          if (saves.TryGetString(k, out string value))
            sb.Append($"\t{k} ({value})\n");
        }
      }

      message = sb.ToString();
      return !string.IsNullOrEmpty(message);
    }

    /// <summary>
    /// Hooks or unhooks the Rhino event watchers that do the tracking. Called
    /// when the plug-in loads and whenever command tracking is toggled.
    /// </summary>
    internal static void HookRhinoEvents(bool enable)
    {
      if (enable == g_events_hooked)
        return;

      if (enable)
      {
        RhinoDoc.BeginSaveDocument += OnBeginSaveDocument;
        RhinoDoc.EndSaveDocument += OnEndSaveDocument;
        Rhino.Commands.Command.EndCommand += OnEndCommand;
      }
      else
      {
        RhinoDoc.BeginSaveDocument -= OnBeginSaveDocument;
        RhinoDoc.EndSaveDocument -= OnEndSaveDocument;
        Rhino.Commands.Command.EndCommand -= OnEndCommand;
      }

      g_events_hooked = enable;
    }

    // Milliseconds keep rapid saves from colliding; the UTC offset keeps times
    // unambiguous across time zones. Older files use "yyyy-MM-dd HH:mm:ss",
    // which still sorts correctly alongside this format.
    internal const string dateFormat = "yyyy-MM-dd HH:mm:ss.fff zzz";

    /// <summary>
    /// RhinoDoc.BeginSaveDocument event handler
    /// </summary>
    public static void OnBeginSaveDocument(object sender, DocumentSaveEventArgs args)
    {
      if (args.ExportSelected)
        return;

      // Only .3dm files carry plug-in data
      if (!string.Equals(Path.GetExtension(args.FileName), ".3dm", StringComparison.OrdinalIgnoreCase))
        return;

      CommandTrackerViewModel vm = GetFromDocument(args.Document);
      if (null != vm)
      {
        // Plug-in data is written during the save, so the entry must be added
        // now. OnEndSaveDocument removes it if the file was not written.
        DateTime date = DateTime.Now;
        string key = date.ToString(dateFormat, CultureInfo.InvariantCulture);
        vm.SaveDictionary.Set(key, Environment.UserName);
        vm.m_pending_save_key = key;
        vm.m_pending_save_time = date;
      }
    }

    /// <summary>
    /// RhinoDoc.EndSaveDocument event handler
    /// </summary>
    public static void OnEndSaveDocument(object sender, DocumentSaveEventArgs args)
    {
      CommandTrackerViewModel vm = GetFromDocument(args.Document);
      if (null == vm || null == vm.m_pending_save_key)
        return;

      // A save may write to a temporary file that is then moved into place
      // (Mac safe-save), so also check the document's final path.
      bool written = WasWrittenSince(args.FileName, vm.m_pending_save_time)
        || WasWrittenSince(args.Document?.Path, vm.m_pending_save_time);
      if (!written)
        vm.SaveDictionary.Remove(vm.m_pending_save_key);

      vm.m_pending_save_key = null;
    }

    /// <summary>
    /// Returns true if the file exists and was written at or after the given time
    /// </summary>
    private static bool WasWrittenSince(string path, DateTime time)
    {
      if (string.IsNullOrEmpty(path) || !File.Exists(path))
        return false;
      // Allow for coarse file system timestamp resolution
      return File.GetLastWriteTime(path) >= time.AddSeconds(-2);
    }

    /// <summary>
    /// Command.EndCommand event handler
    /// </summary>
    private static void OnEndCommand(object sender, CommandEventArgs args)
    {
      if (args.CommandResult == Result.Success)
      {
        CommandTrackerViewModel vm = GetFromDocument(args.Document);
        if (null != vm)
        {
          ArchivableDictionary commands = vm.CommandDictionary;
          string key = args.CommandEnglishName;
          int value = commands.Getint(key, 0);
          value++;
          commands.Set(key, value);
        }
      }
    }

    /// <summary>
    /// Gets a view model from the document
    /// </summary>
    public static CommandTrackerViewModel GetFromDocument(RhinoDoc doc)
    {
      return doc?.RuntimeData.GetValue(typeof(CommandTrackerViewModel), rhinoDoc => new CommandTrackerViewModel(rhinoDoc.RuntimeSerialNumber));
    }

    /// <summary>
    /// Write document data
    /// </summary>
    public static void WriteDocument(RhinoDoc doc, BinaryArchiveWriter archive, FileWriteOptions options)
    {
      CommandTrackerViewModel vm = GetFromDocument(doc);
      if (null != vm)
      {
        archive.Write3dmChunkVersion(MAJOR, MINOR);
        archive.WriteDictionary(vm.CommandDictionary);
        archive.WriteDictionary(vm.SaveDictionary);
      }
    }

    /// <summary>
    /// Read document data
    /// </summary>
    public static void ReadDocument(RhinoDoc doc, BinaryArchiveReader archive, FileReadOptions options)
    {
      CommandTrackerViewModel vm = GetFromDocument(doc);
      if (null != vm)
      {
        archive.Read3dmChunkVersion(out int major, out int minor);
        if (major == MAJOR)
        {
          if (minor >= 0)
          {
            ArchivableDictionary commands = archive.ReadDictionary();
            if (null != commands && options.OpenMode)
              vm.CommandDictionary = commands;
          }
          if (minor >= 1)
          {
            ArchivableDictionary saves = archive.ReadDictionary();
            if (null != saves && options.OpenMode)
              vm.SaveDictionary = saves;
          }
        }
      }
    }
  }
}
