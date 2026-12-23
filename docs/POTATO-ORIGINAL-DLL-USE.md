# Archived Potato DLL workflow

This file's earlier instructions covered the archive's `version.dll` proxy and a separate startup-import path. They are **not the current implementation** and should not be followed for this feature.

The current path uses the OpenGL profile from `potato.zip` inside the ordinary `BSIShaders.dll` module, with the Shader Settings on/off and strength controls. It does not replace Windows system DLLs, forward `version.dll` exports, patch an executable import table, or load/execute a supplied DLL. See [POTATO-DIRECT-INJECTION.md](POTATO-DIRECT-INJECTION.md).
