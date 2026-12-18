# Original v0.4 installer sources

The original v0.4 release executable is an unsigned native Windows x64 bootstrapper. It uses the installed Windows .NET Framework compiler at install time, and does not use a VBS, CMD or PowerShell script.

The files here are the original C bootstrap, import-table assembly, linker layout and C# installation helper, including the embedded application source. The embedded application matches src/OrionBridge.cs. The original executable was constructed from GCC/assembler/linker output and a PE header packaging step.

For subsequent builds, use the standard Inno Setup recipe and Windows GitHub Actions workflow in the main repository instead; it builds the application before packaging, rather than at installation. The workflow has not yet been validated on a Windows runner. The original release installer is beta and has not been validated on Windows in the build environment.
