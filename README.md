CommandTracker
==============

CommandTracker is a simple utility plug-in that tracks the Rhino commands you run.

CommandTracker is available in Rhino via the [PackageManager](https://www.rhino3d.com/features/package-manager/).

Privacy
-------
CommandTracker stores the following in each .3dm file you save:

* The name of each command you run successfully, and how many times you ran it
* The date, time, and operating system user name of each save

This information is saved inside the .3dm file and travels with it, so anyone you share the file with can read it. CommandTracker does not send this information anywhere; it never leaves the file unless you share the file.

Tracking is on by default. To turn it off, run `CommandTracker` and set `Enable` to `Off`. This applies to all documents and stays off until you turn it back on. Turning tracking off pauses recording but keeps existing history. To erase a file's history, run `CommandTracker`, choose `Clear`, then save the file.

Building Sample
--------------------
To build the sample, you are going to need:

* Rhinoceros 9 (https://www.rhino3d.com)
* Microsoft Visual Studio 2026
* Microsoft .NET 10 SDK

Legal Stuff
-----------
This source code is licensed under the [MIT License](https://github.com/dalefugier/CommandTracker/blob/9/LICENSE).
