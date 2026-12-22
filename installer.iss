#define AppName "QueryGuard"
#define AppVersion "0.3.2"
#define AppPublisher "QueryGuard"
#define AppExeName "QueryGuard.exe"

[Setup]
AppId={{0C08E1D6-3BD2-4DAA-B505-635FB86396F9}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
OutputDir=installer-output
OutputBaseFilename=QueryGuard-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#AppExeName}
#if FileExists("icon.ico")
SetupIconFile=icon.ico
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.DesktopIcon=Create a desktop shortcut
english.Shortcuts=Shortcuts:
english.InstallOllama=Installing verified Ollama…
english.DownloadModel=Downloading Qwen 3.5 4B (about 3.4 GB)…
english.LaunchApp=Launch %1
russian.DesktopIcon=Создать ярлык на рабочем столе
russian.Shortcuts=Ярлыки:
russian.InstallOllama=Установка проверенной Ollama…
russian.DownloadModel=Загрузка Qwen 3.5 4B (около 3,4 ГБ)…
russian.LaunchApp=Запустить %1

[Files]
Source: "dist\QueryGuard\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "install-model.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "install-ollama.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:Shortcuts}"

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-ollama.ps1"""; StatusMsg: "{cm:InstallOllama}"; Flags: waituntilterminated; Check: not OllamaInstalled
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-model.ps1"""; StatusMsg: "{cm:DownloadModel}"; Flags: waituntilterminated; Check: ShouldInstallModel
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchApp,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
function OllamaInstalled: Boolean;
begin
  Result := FileExists(ExpandConstant('{localappdata}\Programs\Ollama\ollama.exe')) or
    (FileSearch('ollama.exe', GetEnv('PATH')) <> '');
end;

function ShouldInstallModel: Boolean;
begin
  Result := CompareText(ExpandConstant('{param:SKIPMODEL|0}'), '1') <> 0;
end;
