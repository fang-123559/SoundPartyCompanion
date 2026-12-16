; SPDX-License-Identifier: GPL-2.0-or-later
; Endpoint binding follows Equalizer APO 1.4.2 DeviceAPOInfo.cpp by Jonas Thedering.
#ifndef ApoPayloadDir
  #error ApoPayloadDir is required
#endif
#ifndef ApoLicenseFile
  #error ApoLicenseFile is required
#endif
#ifndef FftwLicenseFile
  #error FftwLicenseFile is required
#endif
#ifndef SndFileLicenseFile
  #error SndFileLicenseFile is required
#endif
#define SetupFileName "SoundPartyCompanion.EqualizerSetup"

[Setup]
AppId={{C19F5CB9-1723-4D2B-A45F-96B49B170EF4}
AppName=Equalizer APO for Sound Party Companion
AppVersion=1.4.2
DefaultDirName={code:ChooseInstallDirectory}
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
Uninstallable=FreshInstall
PrivilegesRequired=admin
SetupArchitecture=x64
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.22000
SetupMutex=Global\SoundPartyCompanion.EqualizerSetup
CloseApplications=no
RestartApplications=no
OutputBaseFilename={#SetupFileName}
Compression=lzma2
SolidCompression=yes

[Dirs]
Name: "{app}\config"; Permissions: users-modify; Flags: uninsneveruninstall; Check: FreshInstall

[Files]
Source: "{#ApoPayloadDir}\EqualizerAPO.dll"; DestDir: "{app}"; Flags: ignoreversion; Check: FreshInstall
Source: "{#ApoPayloadDir}\fftw3f.dll"; DestDir: "{app}"; Flags: ignoreversion; Check: FreshInstall
Source: "{#ApoPayloadDir}\sndfile.dll"; DestDir: "{app}"; Flags: ignoreversion; Check: FreshInstall
Source: "{#ApoLicenseFile}"; DestDir: "{app}"; DestName: "LICENSE.txt"; Check: FreshInstall
Source: "{#FftwLicenseFile}"; DestDir: "{app}"; DestName: "FFTW-COPYING.txt"; Check: FreshInstall
Source: "{#SndFileLicenseFile}"; DestDir: "{app}"; DestName: "libsndfile-COPYING.txt"; Check: FreshInstall
Source: "default-config.txt"; DestDir: "{app}\config"; DestName: "config.txt"; Flags: onlyifdoesntexist uninsneveruninstall; Check: FreshInstall

[Code]
const
  ApoKey = 'SOFTWARE\EqualizerAPO';
  BindingRoot = ApoKey + '\Sound Party Companion bindings';
  RenderKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\';
  AudioKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Audio';
  ProtectedAudio = 'DisableProtectedAudioDG';
  PreMix = '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}';
  PostMix = '{EC1CC9CE-FAED-4822-828A-82A81A6F018F}';
  PostClassKey = 'SOFTWARE\Classes\CLSID\' + PostMix + '\InprocServer32';
  Effects = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},';
  Modes = '{d3993a3f-99c2-4402-b5ec-a92a0367664b},';
  DefaultMode = '{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}';
  DisabledEffects = '{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5';
  DeviceName = '{b3f8fa53-0004-438e-9003-51a46e139bfc},6';
  DeviceFormat = '{f19f064d-082c-4e27-bc73-6882a1bb8e4c},0';
  NoValue = '!VALUE';
  FixedDirectory = '{commonpf64}\SoundPartyCompanion Equalizer APO';
  VcRuntimeKey = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  VcRuntimeHash = 'CC0FF0EB1DC3F5188AE6300FAEF32BF5BEEBA4BDD6E8E445A9184072096B713B';
  VcRuntimeUrl = 'https://download.visualstudio.microsoft.com/download/pr/73aabf2e-9532-4f68-99f7-3247081a619c/' +
    VcRuntimeHash + '/VC_redist.x64.exe';
  ServiceStopped = 1;
  ServiceStopPending = 3;
  ServiceRunning = 4;
  ExitStereoUnavailable = 20;
  ExitUnsupportedSpeakerName = 21;
  ExitInvalidInstallDirectory = 22;
  ExitIncompleteApo = 23;
  ExitRuntimeDownload = 24;
  ExitRuntimeInstall = 25;
  ExitApoRegistration = 26;
  ExitEndpointBinding = 27;
  ExitAudioRestart = 28;
  ExitEndpointRollback = 29;

type
  TAudioServiceStatus = record
    ServiceType, CurrentState, ControlsAccepted, Win32ExitCode,
    ServiceSpecificExitCode, CheckPoint, WaitHint: Cardinal;
  end;

function OpenServiceManager(Machine, Database: Cardinal; Access: Cardinal): THandle;
  external 'OpenSCManagerW@advapi32.dll stdcall';
function OpenAudioService(Manager: THandle; Name: String; Access: Cardinal): THandle;
  external 'OpenServiceW@advapi32.dll stdcall';
function ReadServiceState(Service: THandle; var Status: TAudioServiceStatus): Integer;
  external 'QueryServiceStatus@advapi32.dll stdcall';
function SendServiceControl(Service: THandle; Control: Cardinal; var Status: TAudioServiceStatus): Integer;
  external 'ControlService@advapi32.dll stdcall';
function StartAudioService(Service: THandle; ArgumentCount, Arguments: Cardinal): Integer;
  external 'StartServiceW@advapi32.dll stdcall';
function CloseService(Service: THandle): Integer;
  external 'CloseServiceHandle@advapi32.dll stdcall';

var
  Target: String;
  InstallApo: Boolean;
  SetupResult: Integer;
  RegistrationStarted: Boolean;
  ProtectionChanged: Boolean;
  UninstallOwnedRegistration: Boolean;

function FreshInstall: Boolean;
begin
  Result := InstallApo and (SetupResult = 0);
end;

function ChooseInstallDirectory(Param: String): String;
begin
  if not RegQueryStringValue(HKLM64, ApoKey, 'InstallPath', Result) then
    Result := ExpandConstant(FixedDirectory);
end;

function IsGuid(Value: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if Length(Value) <> 38 then Exit;
  if (Value[1] <> '{') or (Value[38] <> '}') then Exit;
  for I := 2 to 37 do begin
    if (I = 10) or (I = 15) or (I = 20) or (I = 25) then begin
      if Value[I] <> '-' then Exit;
    end else if Pos(Value[I], '0123456789ABCDEF') = 0 then Exit;
  end;
  Result := True;
end;

function ValidateStereoSpeaker(Id: String): Integer;
var
  Key, Name: String;
  State: Cardinal;
  Format: AnsiString;
begin
  Result := ExitStereoUnavailable;
  if not IsGuid(Id) then Exit;
  Key := RenderKey + Id;
  if not RegQueryDWordValue(HKLM64, Key, 'DeviceState', State) then Exit;
  if (State and 15) <> 1 then Exit;
  if not RegQueryBinaryValue(HKLM64, Key + '\Properties', DeviceFormat, Format) then Exit;
  if Length(Format) < 26 then Exit;
  { DeviceFormat has an eight-byte property header followed by WAVEFORMATEX. }
  if (Ord(Format[11]) <> 2) or (Ord(Format[12]) <> 0) then Exit;
  Result := ExitUnsupportedSpeakerName;
  if not RegQueryStringValue(HKLM64, Key + '\Properties', DeviceName, Name) then Exit;
  Name := Lowercase(Trim(Name));
  StringChangeEx(Name, ' ', '', True);
  if (Name = 'xiaomi蓝牙音箱pro') or (Name = '小米蓝牙音箱pro') or
     (Name = 'xiaomisoundparty') then Result := 0;
end;

function InitializeSetup: Boolean;
begin
  Target := Uppercase(ExpandConstant('{param:SPCENDPOINT|}'));
  Result := IsGuid(Target);
  InstallApo := not RegValueExists(HKLM64, ApoKey, 'InstallPath') and
                not RegValueExists(HKLM64, ApoKey, 'ConfigPath') and
                not RegKeyExists(HKLM64, PostClassKey);
end;

function HasVcRuntime: Boolean;
var
  Installed, Major, Minor: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, VcRuntimeKey, 'Installed', Installed) and (Installed = 1) and
    RegQueryDWordValue(HKLM64, VcRuntimeKey, 'Major', Major) and
    RegQueryDWordValue(HKLM64, VcRuntimeKey, 'Minor', Minor) and
    ((Major > 14) or ((Major = 14) and (Minor >= 40))) and
    FileExists(ExpandConstant('{sys}\msvcp140.dll')) and
    FileExists(ExpandConstant('{sys}\vcruntime140.dll')) and
    FileExists(ExpandConstant('{sys}\vcruntime140_1.dll'));
end;

function CheckPrerequisites: Integer;
var
  ConfigPath, ServerPath, VcRuntime: String;
  Code: Integer;
begin
  Result := ValidateStereoSpeaker(Target);
  if Result <> 0 then Exit;
  if CompareText(ExpandConstant('{app}'), ChooseInstallDirectory('')) <> 0 then begin
    Result := ExitInvalidInstallDirectory;
    Exit;
  end;
  if not InstallApo then begin
    if not RegQueryStringValue(HKLM64, ApoKey, 'ConfigPath', ConfigPath) or
       not RegQueryStringValue(HKLM64, PostClassKey, '', ServerPath) or
       not FileExists(AddBackslash(ConfigPath) + 'config.txt') or
       not FileExists(ServerPath) then
      Result := ExitIncompleteApo;
  end else if not HasVcRuntime then begin
    try
      VcRuntime := 'VC_redist.x64.exe';
      DownloadTemporaryFile(VcRuntimeUrl, VcRuntime, VcRuntimeHash, nil);
    except
      Log(GetExceptionMessage);
      Result := ExitRuntimeDownload;
      Exit;
    end;
    try
      if not Exec(AddBackslash(ExpandConstant('{tmp}')) + VcRuntime, '/install /quiet /norestart',
                  ExpandConstant('{sys}'), SW_HIDE, ewWaitUntilTerminated, Code) or
         ((Code <> 0) and (Code <> 3010)) or not HasVcRuntime then
        Result := ExitRuntimeInstall;
    except
      Log(GetExceptionMessage);
      Result := ExitRuntimeInstall;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  SetupResult := CheckPrerequisites;
  if SetupResult <> 0 then begin
    { Inno only reports custom codes on completion. Complete without copying files,
      creating an uninstaller, or touching audio settings. Use an existing directory. }
    WizardForm.DirEdit.Text := ExpandConstant('{commonpf64}');
  end;
  Result := '';
end;

procedure Require(Succeeded: Boolean; Message: String);
begin
  if not Succeeded then RaiseException(Message);
end;

function ReadEffect(Key, Name: String): String;
begin
  if not RegQueryStringValue(HKLM64, Key, Name, Result) then begin
    if RegValueExists(HKLM64, Key, Name) then RaiseException('Unsupported endpoint effect type.');
    Result := NoValue;
  end;
end;

function EffectName(Index: Integer): String;
begin
  case Index of
    0: Result := Effects + '1';
    1: Result := Effects + '2';
    2: Result := Effects + '5';
    3: Result := Effects + '6';
    4: Result := Effects + '7';
  end;
end;

function TryRestoreEffect(Key, Name, Original: String): Boolean;
var
  Current: String;
begin
  if Original = NoValue then
    Result := not RegValueExists(HKLM64, Key, Name) or RegDeleteValue(HKLM64, Key, Name)
  else
    Result := (RegQueryStringValue(HKLM64, Key, Name, Current) and (Current = Original)) or
              RegWriteStringValue(HKLM64, Key, Name, Original);
end;

procedure RestoreEffect(Key, Name, Original: String);
begin
  Require(TryRestoreEffect(Key, Name, Original), 'Could not write an endpoint effect.');
end;

function EqualEffect(A, B: String): Boolean;
begin
  Result := CompareText(A, B) = 0;
end;

function WaitForServiceState(Service: THandle; Desired: Cardinal): Boolean;
var
  Attempt: Integer;
  Status: TAudioServiceStatus;
begin
  Result := False;
  for Attempt := 0 to 100 do begin
    if ReadServiceState(Service, Status) = 0 then Exit;
    if Status.CurrentState = Desired then begin
      Result := True;
      Exit;
    end;
    Sleep(100);
  end;
end;

function RestartAudio: Boolean;
var
  Manager, Service: THandle;
  Status: TAudioServiceStatus;
begin
  Result := False;
  Manager := OpenServiceManager(0, 0, 1); { SC_MANAGER_CONNECT }
  if Manager = 0 then Exit;
  try
    Service := OpenAudioService(Manager, 'Audiosrv', $34); { Query, start, stop }
    if Service = 0 then Exit;
    try
      if ReadServiceState(Service, Status) = 0 then Exit;
      if (Status.CurrentState <> ServiceStopped) and (Status.CurrentState <> ServiceStopPending) then
        if SendServiceControl(Service, 1, Status) = 0 then Exit;
      if not WaitForServiceState(Service, ServiceStopped) then Exit;
      StartAudioService(Service, 0, 0);
      Result := WaitForServiceState(Service, ServiceRunning);
    finally
      CloseService(Service);
    end;
  finally
    CloseService(Manager);
  end;
end;

procedure BindEndpoint;
var
  Key, Child, Backup, PreChild, PostChild: String;
  Prior: array[0..4] of String;
  I, PostSlot: Integer;
  PriorDisabled: Cardinal;
  HasDisabled, AddedSfxMode, AddedMfxMode, NewChild, AlreadyPostMix, ChangingPair, Recovered: Boolean;
begin
  Key := RenderKey + Target + '\FxProperties';
  Child := ApoKey + '\Child APOs\' + Target;
  Backup := BindingRoot + '\' + Target;
  for I := 0 to 4 do
    Prior[I] := ReadEffect(Key, EffectName(I));
  HasDisabled := RegQueryDWordValue(HKLM64, Key, DisabledEffects, PriorDisabled);
  AlreadyPostMix := EqualEffect(Prior[1], PostMix) or EqualEffect(Prior[3], PostMix) or
                    EqualEffect(Prior[4], PostMix);
  if AlreadyPostMix and (not HasDisabled or (PriorDisabled = 0)) then Exit;

  NewChild := not AlreadyPostMix and not RegKeyExists(HKLM64, Child);
  ChangingPair := NewChild;
  PostSlot := 3;
  if not AlreadyPostMix and not NewChild then begin
    { Keep an existing pre-mix binding and its original backup. }
    if EqualEffect(Prior[0], PreMix) then PostSlot := 1
    else Require(EqualEffect(Prior[2], PreMix), 'The endpoint already has an incomplete APO binding.');
  end;
  if not AlreadyPostMix then begin
    Require(not RegValueExists(HKLM64, Key, Effects + '13') and
            not RegValueExists(HKLM64, Key, Effects + '14'), 'This endpoint uses a different effects layout.');
    if NewChild then
      Require(not EqualEffect(Prior[0], PreMix) and not EqualEffect(Prior[2], PreMix),
              'The existing pre-mix binding has no backup.');
  end;

  AddedSfxMode := ChangingPair and not RegValueExists(HKLM64, Key, Modes + '5');
  AddedMfxMode := not AlreadyPostMix and (PostSlot = 3) and not RegValueExists(HKLM64, Key, Modes + '6');
  try
    if NewChild then begin
      for I := 0 to 4 do
        Require(RegWriteStringValue(HKLM64, Child, EffectName(I), Prior[I]), 'Could not save endpoint effects.');
      PreChild := Prior[2];
      PostChild := Prior[3];
      if (Prior[2] = NoValue) and (Prior[3] = NoValue) then begin
        PreChild := Prior[0];
        PostChild := Prior[1];
      end;
      if PreChild = NoValue then PreChild := '';
      if PostChild = NoValue then PostChild := '';
      Require(RegWriteStringValue(HKLM64, Child, 'PreMixChild', PreChild) and
              RegWriteStringValue(HKLM64, Child, 'PostMixChild', PostChild) and
              RegWriteStringValue(HKLM64, Child, 'AllowSilentBufferModification', 'false') and
              RegWriteStringValue(HKLM64, Child, 'Version', '2'), 'Could not save the APO binding.');
    end;
    if ChangingPair then begin
      RestoreEffect(Key, EffectName(0), NoValue);
      RestoreEffect(Key, EffectName(1), NoValue);
      RestoreEffect(Key, EffectName(2), PreMix);
    end;
    if not AlreadyPostMix then
      RestoreEffect(Key, EffectName(PostSlot), PostMix);
    if AddedSfxMode then
      Require(RegWriteMultiStringValue(HKLM64, Key, Modes + '5', DefaultMode), 'Could not set the stream mode.');
    if AddedMfxMode then
      Require(RegWriteMultiStringValue(HKLM64, Key, Modes + '6', DefaultMode), 'Could not set the mix mode.');
    if HasDisabled then
      Require(RegDeleteValue(HKLM64, Key, DisabledEffects), 'Could not enable endpoint effects.');
    if NewChild and RegValueExists(HKLM64, ApoKey, 'SoundPartyCompanionOwned') then begin
      Require(RegWriteDWordValue(HKLM64, Backup, 'CreatedSfxMode', Ord(AddedSfxMode)) and
              RegWriteDWordValue(HKLM64, Backup, 'CreatedMfxMode', Ord(AddedMfxMode)),
              'Could not save the endpoint rollback information.');
      if HasDisabled then
        Require(RegWriteDWordValue(HKLM64, Backup, 'PriorDisabledEffects', PriorDisabled),
                'Could not save the previous enhancement setting.');
    end;
    if not RestartAudio then begin
      SetupResult := ExitAudioRestart;
      RaiseException('Windows Audio could not be restarted.');
    end;
  except
    Recovered := True;
    if ChangingPair then
      for I := 0 to 2 do
        if not TryRestoreEffect(Key, EffectName(I), Prior[I]) then Recovered := False;
    if not AlreadyPostMix and not TryRestoreEffect(Key, EffectName(PostSlot), Prior[PostSlot]) then
      Recovered := False;
    if AddedSfxMode and RegValueExists(HKLM64, Key, Modes + '5') and
       not RegDeleteValue(HKLM64, Key, Modes + '5') then Recovered := False;
    if AddedMfxMode and RegValueExists(HKLM64, Key, Modes + '6') and
       not RegDeleteValue(HKLM64, Key, Modes + '6') then Recovered := False;
    if HasDisabled and not RegWriteDWordValue(HKLM64, Key, DisabledEffects, PriorDisabled) then
      Recovered := False;
    if NewChild and Recovered then begin
      RegDeleteKeyIncludingSubkeys(HKLM64, Child);
      RegDeleteKeyIncludingSubkeys(HKLM64, Backup);
    end;
    RestartAudio;
    if not Recovered then begin
      RegistrationStarted := False;
      SetupResult := ExitEndpointRollback;
      RaiseException('Could not roll back the endpoint effects. The backup has been retained.');
    end;
    RaiseException(GetExceptionMessage);
  end;
end;

procedure RemoveOwnedRegistration(RestoreProtection: Boolean);
var
  PreviousProtection: Cardinal;
  Registered, Expected: String;
begin
  Expected := ExpandConstant('{app}\EqualizerAPO.dll');
  if RegQueryStringValue(HKLM64, PostClassKey, '', Registered) and EqualEffect(Registered, Expected) then
    UnregisterServer(True, Expected, False);
  if RestoreProtection then begin
    if RegQueryDWordValue(HKLM64, ApoKey, 'SoundPartyCompanionPriorProtection', PreviousProtection) then
      RegWriteDWordValue(HKLM64, AudioKey, ProtectedAudio, PreviousProtection)
    else
      RegDeleteValue(HKLM64, AudioKey, ProtectedAudio);
  end;
  RegDeleteValue(HKLM64, ApoKey, 'SoundPartyCompanionPriorProtection');
  RegDeleteValue(HKLM64, ApoKey, 'SoundPartyCompanionOwned');
  RegDeleteValue(HKLM64, ApoKey, 'InstallPath');
  RegDeleteValue(HKLM64, ApoKey, 'ConfigPath');
end;

procedure RegisterOwnedApo;
var
  PreviousProtection: Cardinal;
  ExistingPath: String;
begin
  Require(not RegValueExists(HKLM64, ApoKey, 'InstallPath') and
          not RegValueExists(HKLM64, ApoKey, 'ConfigPath') and
          not RegKeyExists(HKLM64, PostClassKey), 'An Equalizer APO installation appeared during setup.');
  RegistrationStarted := True;
  Require(RegWriteDWordValue(HKLM64, ApoKey, 'SoundPartyCompanionOwned', 1), 'Could not record the APO installation.');
  if RegQueryDWordValue(HKLM64, AudioKey, ProtectedAudio, PreviousProtection) then
    Require(RegWriteDWordValue(HKLM64, ApoKey, 'SoundPartyCompanionPriorProtection', PreviousProtection),
            'Could not save the previous audio engine setting.');
  Require(RegWriteStringValue(HKLM64, ApoKey, 'InstallPath', ExpandConstant('{app}')) and
          RegWriteStringValue(HKLM64, ApoKey, 'ConfigPath', ExpandConstant('{app}\config')),
          'Could not register Equalizer APO settings.');
  ProtectionChanged := RegWriteDWordValue(HKLM64, AudioKey, ProtectedAudio, 1);
  Require(ProtectionChanged, 'Could not set the Windows audio engine policy required by Equalizer APO.');
  RegisterServer(True, ExpandConstant('{app}\EqualizerAPO.dll'), True);
  Require(RegQueryStringValue(HKLM64, PostClassKey, '', ExistingPath) and
          EqualEffect(ExistingPath, ExpandConstant('{app}\EqualizerAPO.dll')), 'Could not verify APO registration.');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep <> ssPostInstall) or (SetupResult <> 0) then Exit;
  try
    if InstallApo then begin
      SetupResult := ExitApoRegistration;
      RegisterOwnedApo;
    end;
    SetupResult := ValidateStereoSpeaker(Target);
    Require(SetupResult = 0, 'The selected stereo speaker is no longer available.');
    SetupResult := ExitEndpointBinding;
    BindEndpoint;
    SetupResult := 0;
  except
    Log(GetExceptionMessage);
    if RegistrationStarted then begin
      RemoveOwnedRegistration(ProtectionChanged);
      RestartAudio;
    end;
  end;
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := SetupResult;
end;

function InitializeUninstall: Boolean;
var
  Registered, InstallPath: String;
  Owned: Cardinal;
begin
  RegQueryStringValue(HKLM64, ApoKey, 'InstallPath', InstallPath);
  RegQueryStringValue(HKLM64, PostClassKey, '', Registered);
  UninstallOwnedRegistration := RegQueryDWordValue(HKLM64, ApoKey, 'SoundPartyCompanionOwned', Owned) and
    (Owned = 1) and EqualEffect(InstallPath, ExpandConstant('{app}')) and
    EqualEffect(Registered, ExpandConstant('{app}\EqualizerAPO.dll'));
  { A setup that rolled back its registration can still have removable files. }
  Result := UninstallOwnedRegistration or
    (not EqualEffect(InstallPath, ExpandConstant('{app}')) and
     not EqualEffect(Registered, ExpandConstant('{app}\EqualizerAPO.dll')));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Endpoints: TArrayOfString;
  Id, Key, Child, Backup, Prior, Mode: String;
  I, Slot: Integer;
  Flag: Cardinal;
begin
  if (CurUninstallStep <> usUninstall) or not UninstallOwnedRegistration then Exit;
  if RegGetSubkeyNames(HKLM64, BindingRoot, Endpoints) then begin
    for I := 0 to GetArrayLength(Endpoints) - 1 do begin
      Id := Uppercase(Endpoints[I]);
      if IsGuid(Id) then begin
        Key := RenderKey + Id + '\FxProperties';
        Child := ApoKey + '\Child APOs\' + Id;
        Backup := BindingRoot + '\' + Id;
        if EqualEffect(ReadEffect(Key, EffectName(2)), PreMix) and
           EqualEffect(ReadEffect(Key, EffectName(3)), PostMix) then begin
          for Slot := 0 to 3 do
            if RegQueryStringValue(HKLM64, Child, EffectName(Slot), Prior) then
              RestoreEffect(Key, EffectName(Slot), Prior);
          if RegQueryDWordValue(HKLM64, Backup, 'CreatedSfxMode', Flag) and (Flag = 1) and
             RegQueryMultiStringValue(HKLM64, Key, Modes + '5', Mode) and (Mode = DefaultMode) then
            RegDeleteValue(HKLM64, Key, Modes + '5');
          if RegQueryDWordValue(HKLM64, Backup, 'CreatedMfxMode', Flag) and (Flag = 1) and
             RegQueryMultiStringValue(HKLM64, Key, Modes + '6', Mode) and (Mode = DefaultMode) then
            RegDeleteValue(HKLM64, Key, Modes + '6');
          if RegQueryDWordValue(HKLM64, Backup, 'PriorDisabledEffects', Flag) and
             not RegValueExists(HKLM64, Key, DisabledEffects) then
            RegWriteDWordValue(HKLM64, Key, DisabledEffects, Flag);
          RegDeleteKeyIncludingSubkeys(HKLM64, Child);
        end;
        RegDeleteKeyIncludingSubkeys(HKLM64, Backup);
      end;
    end;
    RegDeleteKeyIfEmpty(HKLM64, BindingRoot);
  end;
  RemoveOwnedRegistration(True);
  RestartAudio;
end;
