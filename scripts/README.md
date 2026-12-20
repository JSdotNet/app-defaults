# Scripts

Repository automation, one `verb-noun` file per task, following
[ADR 0015](../defaults/arc42/adr/0015-scripts.md): PowerShell 7 when the script only runs commands, a C#
file-based app when it holds logic.

```powershell
pwsh scripts/<verb-noun>.ps1
dotnet run scripts/<verb-noun>.cs
```
