; Installatore Windows di IP-DESK-CTRL (Inno Setup 6)
; Uso: ISCC /DAppVersion=0.1.0 /DArch=x64|x86|arm64 /DSourceDir=<cartella con IP-DESK-CTRL.exe> /DOutDir=<uscita> IP-DESK-CTRL.iss

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef Win
  #define Win "win"
#endif

[Setup]
; .NET 8 non parte su Windows 7/8/8.1 (manca GetSystemTimePreciseAsFileTime in KERNEL32): l'installatore si ferma prima;
; per Windows 7 SP1, 8 e 8.1 c'è il pacchetto win7 (.NET 6, /DWin=win7)
#if Win == "win7"
MinVersion=6.1sp1
#else
MinVersion=10.0
#endif
AppId={{3E8B1C55-9A2D-4C71-B0F4-6D2E5A7C9B13}
AppName=IP-DESK-CTRL
AppVersion={#AppVersion}
AppVerName=IP-DESK-CTRL {#AppVersion}
AppPublisher=ic8tem
AppPublisherURL=https://github.com/ic8tem/IP-DESK-CTRL
AppSupportURL=https://github.com/ic8tem/IP-DESK-CTRL
DefaultDirName={autopf}\IP-DESK-CTRL
DefaultGroupName=IP-DESK-CTRL
DisableProgramGroupPage=yes
OutputDir={#OutDir}
OutputBaseFilename=IP-DESK-CTRL-{#AppVersion}-{#Win}-{#Arch}-setup
SetupIconFile=..\..\src\IpDeskCtrl\Assets\icon.ico
UninstallDisplayIcon={app}\IP-DESK-CTRL.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequiredOverridesAllowed=dialog
InfoBeforeFile=..\..\THIRD-PARTY-NOTICES.txt
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#endif

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "servizio"; Description: "Accesso completo: richieste UAC, schermata di blocco, programmi da amministratore e Ctrl+Alt+Canc (servizio di Windows; serve l'installazione come amministratore)"; GroupDescription: "Accesso:"; Check: IsAdminInstallMode
Name: "ffmpeg"; Description: "Scarica ffmpeg per il video compresso H.264, H.265 e AV1 (circa 150 MB da GitHub; senza, si usano i riquadri JPEG)"; GroupDescription: "Video:"
#ifexist "vdd\VirtualDisplayDriver\MttVDD.inf"
Name: "vdd"; Description: "Monitor virtuali: prepara il driver open source Virtual Display Driver (nessun monitor finché non lo aggiungi dal visore)"; GroupDescription: "Monitor virtuali:"; Check: IsAdminInstallMode
#endif
Name: "autostart"; Description: "Avvia IP-DESK-CTRL all'accesso a Windows (così il PC è sempre raggiungibile col suo numero)"; GroupDescription: "Avvio:"; Flags: unchecked

[Dirs]
; dati del programma (registro, storico, impostazioni di ogni utente): scrivibili da tutti gli utenti;
; le sottocartelle di ogni utente e del servizio il programma le rende private
Name: "{app}\dati"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\IP-DESK-CTRL.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\..\README.md"; DestDir: "{app}"; Flags: ignoreversion
#ifexist "vdd\VirtualDisplayDriver\MttVDD.inf"
; (miglioria di Claude) driver dei monitor virtuali, preparato dall'attività «vdd»
Source: "vdd\*"; DestDir: "{app}\vdd"; Flags: ignoreversion recursesubdirs; Tasks: vdd
Source: "vdd-prepara.ps1"; DestDir: "{app}\vdd"; Flags: ignoreversion; Tasks: vdd
#endif

[Icons]
Name: "{autoprograms}\IP-DESK-CTRL"; Filename: "{app}\IP-DESK-CTRL.exe"
Name: "{autodesktop}\IP-DESK-CTRL"; Filename: "{app}\IP-DESK-CTRL.exe"; Tasks: desktopicon
Name: "{userstartup}\IP-DESK-CTRL"; Filename: "{app}\IP-DESK-CTRL.exe"; Parameters: "--nascosto"; Tasks: autostart

[Registry]
; Ctrl+Alt+Canc generato dal servizio (SendSAS): 1 = permesso ai servizi
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"; ValueType: dword; ValueName: "SoftwareSASGeneration"; ValueData: "1"; Tasks: servizio; Check: IsAdminInstallMode

[Run]
Filename: "{sys}\sc.exe"; Parameters: "create IPDeskCtrl binPath= ""\""{app}\IP-DESK-CTRL.exe\"" --service"" start= auto DisplayName= ""IP-DESK-CTRL accesso completo"""; Flags: runhidden; Tasks: servizio
Filename: "{sys}\sc.exe"; Parameters: "description IPDeskCtrl ""Permette a IP-DESK-CTRL di mostrare e comandare le richieste UAC, la schermata di blocco e i programmi da amministratore durante i collegamenti accettati."""; Flags: runhidden; Tasks: servizio
Filename: "{app}\IP-DESK-CTRL.exe"; Parameters: "--scarica-ffmpeg ""{app}"""; StatusMsg: "Scarico ffmpeg per il video compresso (circa 150 MB)..."; Flags: runhidden waituntilterminated; Tasks: ffmpeg; Check: NoFfmpeg
#ifexist "vdd\VirtualDisplayDriver\MttVDD.inf"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\vdd\vdd-prepara.ps1"""; StatusMsg: "Preparo il driver dei monitor virtuali..."; Flags: runhidden waituntilterminated; Tasks: vdd
#endif
Filename: "{sys}\sc.exe"; Parameters: "start IPDeskCtrl"; Flags: runhidden; Tasks: servizio
; «Avvia IP-DESK-CTRL» a fine installazione: come l'utente che ha avviato l'installatore, NON come amministratore.
; Un programma da amministratore non riceve i file trascinati da Esplora risorse (Windows li blocca, UIPI).
Filename: "{app}\IP-DESK-CTRL.exe"; Description: "{cm:LaunchProgram,IP-DESK-CTRL}"; Flags: nowait postinstall skipifsilent runasoriginaluser
; aggiornamento dal programma (/AGGIORNA): lo si riapre da solo, come l'utente di prima, per riprendere i collegamenti
Filename: "{app}\IP-DESK-CTRL.exe"; Parameters: "--dopo-aggiornamento"; Flags: nowait runasoriginaluser; Check: IsAutoUpdate

[UninstallRun]
Filename: "{sys}\sc.exe"; Parameters: "stop IPDeskCtrl"; Flags: runhidden; RunOnceId: "FermaServizio"
Filename: "{sys}\sc.exe"; Parameters: "delete IPDeskCtrl"; Flags: runhidden; RunOnceId: "TogliServizio"

[UninstallDelete]
Type: files; Name: "{app}\ffmpeg.exe"
Type: files; Name: "{app}\ffmpeg-tolto"

[Code]
#if Arch == "x64"
// (miglioria di Claude) PC con Windows su ARM (Snapdragon): la versione x64 si installa ma in emulazione non funziona
// bene (cattura dello schermo, comandi, ffmpeg). Si avvisa e si propone la versione arm64 giusta.
function InitializeSetup(): Boolean;
var
  Code: Integer;
begin
  Result := True;
  if IsArm64 and not WizardSilent then
  begin
    if MsgBox('Questo PC ha un processore ARM (Windows su ARM, per esempio Snapdragon).' + #13#10 +
              'Questa è la versione per PC Intel/AMD (x64): su ARM gira in emulazione e lo schermo remoto e i comandi possono non funzionare.' + #13#10#13#10 +
              'Scaricare invece la versione giusta (IP-DESK-CTRL-...-win-arm64-setup.exe)?' + #13#10#13#10 +
              'This PC has an ARM processor: this is the x64 (Intel/AMD) version. Download the arm64 version instead?',
              mbConfirmation, MB_YESNO) = IDYES then
    begin
      ShellExec('open', 'https://github.com/ic8tem/IP-DESK-CTRL/releases/latest', '', '', SW_SHOWNORMAL, ewNoWait, Code);
      Result := False;
    end;
  end;
end;
#endif

function NoFfmpeg(): Boolean;
begin
  // ffmpeg tolto apposta dal programma («Disinstalla ffmpeg»): l'aggiornamento non lo riscarica
  Result := not FileExists(ExpandConstant('{app}\ffmpeg.exe')) and not FileExists(ExpandConstant('{app}\ffmpeg-tolto'));
end;

function IsAutoUpdate: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/AGGIORNA') = 0 then Result := True;
end;

// aggiornamento: il servizio usa l'eseguibile, va fermato (e tolto: lo ricrea il setup se richiesto)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\sc.exe'), 'stop IPDeskCtrl', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\sc.exe'), 'delete IPDeskCtrl', '', SW_HIDE, ewWaitUntilTerminated, Code);
  // il programma aperto nelle sessioni degli utenti: chiudendo la finestra si nasconde vicino all'orologio invece di
  // uscire, quindi l'installatore restava ad aspettarlo (finché qualcuno non lo chiudeva a mano). Si chiude qui;
  // a installazione finita lo riaprono il servizio o l'installatore.
  // Senza /T: l'installatore stesso è figlio di IP-DESK-CTRL.exe (del programma che l'ha lanciato con la UAC, o del
  // servizio che aggiorna da solo) e con /T taskkill chiudeva anche lui a metà, senza installare né riaprire niente.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM IP-DESK-CTRL.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(1500);
  Result := '';
end;
