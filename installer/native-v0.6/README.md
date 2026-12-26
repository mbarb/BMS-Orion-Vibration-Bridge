# Native test installer (retired)

Used for the v0.6.2 and v0.6.3 releases only. Later versions are built with `installer/Setup.iss` by GitHub Actions. The description below applies to the v0.6.3 tag.

Run python3 build_setup.py with an optional output file path on x86-64 Linux with GCC and binutils. The resulting unsigned Windows x64 launcher bundles the three C# files and icon, invokes the installed .NET Framework compiler, and retains the previous installation if application compilation fails. No scripts or external downloads are required. The installed EXE has the embedded icon. Prefer the standard Windows/Inno Setup workflow for public distribution after hardware validation.
