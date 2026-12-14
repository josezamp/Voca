; Voca para Windows · instalador por usuario (Inno Setup 6.7 o posterior).
;
; No compilar a mano: scripts\Empaquetar-Instalador.ps1 publica Voca Desktop, valida la versión, la identidad de
; Chrome Web Store y el contenido, y pasa los valores de abajo con /D. Ningún valor de producto se repite acá:
; la versión sale de desktop\Voca.Desktop.csproj, el ID de la extensión de scripts\chrome-web-store.json, el
; responsable de web\src\config\legal.ts y el enlace de la tienda de web\src\config\distribution.ts.
;
; Principios: instalación por usuario sin elevación, sin escribir en HKLM ni en directivas, sin conexiones de red,
; sin tocar los datos de %LOCALAPPDATA%\Voca ni las elecciones de privacidad (las migra Voca Desktop al abrir).

#if Ver < EncodeVer(6, 7, 0)
  #error Se requiere Inno Setup 6.7.0 o posterior.
#endif
#ifndef AppVersion
  #error Falta /DAppVersion. Compilá con scripts\Empaquetar-Instalador.ps1.
#endif
#ifndef ExtensionId
  #error Falta /DExtensionId (ID de Chrome Web Store verificado con su clave pública).
#endif
#if Len(ExtensionId) != 32
  #error El ID de la extensión debe tener 32 caracteres.
#endif
#if ExtensionId == "jpopblnfnakijaigpjeleoibppebpegi"
  #error El instalador no admite el ID de desarrollo.
#endif
#ifndef PayloadDir
  #error Falta /DPayloadDir con la publicación de Voca Desktop.
#endif
#ifndef Publisher
  #error Falta /DPublisher con la identidad verificada del responsable.
#endif
#ifndef RuntimeMode
  #define RuntimeMode "self-contained"
#endif
#if RuntimeMode != "self-contained" && RuntimeMode != "framework-dependent"
  #error RuntimeMode debe ser self-contained o framework-dependent.
#endif
#ifndef RuntimeVersion
  #define RuntimeVersion ""
#endif
#ifndef StoreUrl
  #define StoreUrl ""
#endif
; Fecha fija para los archivos instalados (la del último commit): el mismo código produce el mismo instalador.
#ifndef BuildDate
  #define BuildDate "2000-01-01"
#endif
#ifndef BuildTime
  #define BuildTime "00:00:00"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif
#ifndef OutputName
  #define OutputName "Voca-Setup-" + AppVersion + "-x64"
#endif

#define HostName "ar.voca.desktop"
#define SiteUrl "https://voca.lacasadelplan.com.ar"
#define RuntimeUrl "https://dotnet.microsoft.com/download/dotnet/10.0"

; La variante de prueba solo la compila tests\installer\Probar-Instalador.ps1: usa otro AppId, otra raíz del
; registro y otra carpeta de datos, para probar instalación, actualización y desinstalación sin tocar las claves
; de Chrome y Edge ni los datos reales del usuario. Nunca se distribuye.
#ifdef TestVariant
  #ifndef TestRegistryRoot
    #error La variante de prueba necesita TestRegistryRoot.
  #endif
  #ifndef TestDataRoot
    #error La variante de prueba necesita TestDataRoot.
  #endif
  #define AppIdGuid "92D7E71A-6071-4F1D-A0E7-39B719A381F3"
  #define DisplayName "Voca (prueba del instalador)"
  #define InstallFolder "VocaInstallerTest"
  #define RegRoot TestRegistryRoot
  #define DataRoot TestDataRoot
#else
  #define AppIdGuid "96BB10F7-DA26-4987-9DE0-F491FF523756"
  #define DisplayName "Voca"
  #define InstallFolder "Voca"
  #define RegRoot "Software"
  #define DataRoot "{localappdata}\Voca"
#endif

[Setup]
; El AppId no cambia nunca: identifica la instalación entre versiones y evita duplicados.
AppId={{{#AppIdGuid}}
AppName={#DisplayName}
AppVersion={#AppVersion}
AppVerName={#DisplayName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#SiteUrl}
AppSupportURL={#SiteUrl}
AppUpdatesURL={#SiteUrl}
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Voca
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription=Voca Setup
VersionInfoCompany={#Publisher}
; Por usuario: %LOCALAPPDATA%\Programs\Voca. Sin elevación ni opción de instalar para todos.
PrivilegesRequired=lowest
DefaultDirName={userpf}\{#InstallFolder}
UsePreviousAppDir=yes
DisableDirPage=auto
DisableProgramGroupPage=yes
; Inno Setup 6 oculta la bienvenida por defecto: Voca la muestra (paso 1 del asistente).
DisableWelcomePage=no
AllowNoIcons=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 1809 (LTSC 2019) o posterior. .NET 10 no admite versiones anteriores en la práctica.
MinVersion=10.0.17763
SetupMutex=VocaSetup_{#AppIdGuid}
CloseApplications=no
RestartApplications=no
ChangesAssociations=no
ChangesEnvironment=no
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
Compression=lzma2/max
SolidCompression=yes
TimeStampsInUTC=yes
TouchDate={#BuildDate}
TouchTime={#BuildTime}
SetupLogging=yes
ShowLanguageDialog=auto
UninstallDisplayName={#DisplayName}
UninstallDisplayIcon={app}\voca.ico
SetupIconFile=assets\voca.ico
; Identidad de Voca: paleta oscura de Voca Desktop y logotipo oficial.
WizardStyle=modern dark hidebevels
WizardBackColor=#1B1A26
WizardImageBackColor=#16151F
WizardImageFile=assets\wizard-202.png,assets\wizard-269.png,assets\wizard-336.png,assets\wizard-430.png
WizardSmallImageFile=assets\wizard-small-58.png,assets\wizard-small-77.png,assets\wizard-small-97.png,assets\wizard-small-124.png
#ifdef SignToolName
; Solo cuando Empaquetar-Instalador.ps1 encontró una configuración de firma (ver installer\README.md).
SignTool={#SignToolName}
SignedUninstaller=yes
#endif

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"; InfoBeforeFile: "text\acerca-es.txt"
Name: "en"; MessagesFile: "compiler:Default.isl"; InfoBeforeFile: "text\about-en.txt"

[Messages]
es.WelcomeLabel2=Este asistente instalará Voca Desktop {#AppVersion} para tu usuario de Windows.%n%nNo necesita permisos de administrador. Tus letras y preferencias se conservan.%n%nLa extensión para el navegador se agrega aparte, desde Chrome Web Store.
en.WelcomeLabel2=This wizard will install Voca Desktop {#AppVersion} for your Windows user.%n%nNo administrator rights are needed. Your lyrics and preferences are kept.%n%nThe browser extension is added separately, from the Chrome Web Store.
es.ConfirmUninstall=¿Querés desinstalar Voca Desktop?%n%nTus letras, preferencias y sesión guardada se conservan, salvo que pidas borrarlas en el paso siguiente.
en.ConfirmUninstall=Do you want to uninstall Voca Desktop?%n%nYour lyrics, preferences and saved session are kept unless you ask to delete them in the next step.
es.UninstalledAll=%1 se desinstaló.%n%nTus letras y preferencias se conservan, salvo que hayas elegido borrarlas.%n%nLa extensión de Voca se quita aparte, desde la página de extensiones de Chrome o Edge.
en.UninstalledAll=%1 was uninstalled.%n%nYour lyrics and preferences are kept unless you chose to delete them.%n%nThe Voca extension is removed separately, from the Chrome or Edge extensions page.
es.FinishedLabel=Voca Desktop quedó instalado.%n%nPara usarlo, agregá la extensión de Voca en Chrome o Edge, aceptá su pantalla de divulgación y abrí YouTube Music. La primera vez, Voca Desktop te pregunta qué servicios externos puede consultar.
en.FinishedLabel=Voca Desktop is installed.%n%nTo use it, add the Voca extension in Chrome or Edge, accept its disclosure screen and open YouTube Music. The first time, Voca Desktop asks which external services it may query.

[CustomMessages]
es.LegalCaption=Privacidad y términos
en.LegalCaption=Privacy and terms
es.LegalDescription=Leé cómo Voca trata tus datos.
en.LegalDescription=Read how Voca handles your data.
es.LegalText=La Política de Privacidad explica qué lee la extensión, qué guarda Voca Desktop en tu PC y qué enviaría a Voca Cloud y a LRCLIB si lo autorizás. Los Términos de Uso describen las condiciones del servicio.%n%nInstalar Voca no es aceptar ningún tratamiento de datos: el instalador no se conecta a internet. La extensión te pide su propia aceptación al agregarla, y Voca Desktop te pregunta la primera vez qué servicios externos puede consultar. Hasta que elijas, no consulta ninguno.
en.LegalText=The Privacy Policy explains what the extension reads, what Voca Desktop stores on your PC and what it would send to Voca Cloud and LRCLIB if you allow it. The Terms of Use describe the conditions of the service.%n%nInstalling Voca is not consent to any data processing: the installer does not connect to the internet. The extension asks for its own acceptance when you add it, and Voca Desktop asks the first time which external services it may query. It queries none until you choose.
es.OpenPrivacy=Abrir la Política de Privacidad
en.OpenPrivacy=Open the Privacy Policy
es.OpenTerms=Abrir los Términos de Uso
en.OpenTerms=Open the Terms of Use
es.RequirementsCaption=Verificación de requisitos
en.RequirementsCaption=Requirements check
es.RequirementsDescription=Revisá el estado de tu equipo antes de instalar.
en.RequirementsDescription=Review your computer before installing.
es.ReqWindows=Windows: %1 (x64). Compatible.
en.ReqWindows=Windows: %1 (x64). Supported.
es.ReqRuntimeIncluded=.NET: incluido en Voca (Desktop Runtime %1). No hace falta instalarlo.
en.ReqRuntimeIncluded=.NET: included with Voca (Desktop Runtime %1). No separate install needed.
es.ReqRuntimeFound=.NET Desktop Runtime 10 x64: instalado.
en.ReqRuntimeFound=.NET Desktop Runtime 10 x64: installed.
es.ReqRuntimeMissing=FALTA .NET Desktop Runtime 10 x64. Voca Desktop no va a abrir hasta instalarlo desde la página oficial de Microsoft (pide permisos de administrador). Podés instalar Voca igual e instalar el runtime después.
en.ReqRuntimeMissing=MISSING .NET Desktop Runtime 10 x64. Voca Desktop will not open until you install it from Microsoft's official page (it requires administrator rights). You can install Voca anyway and add the runtime later.
es.OpenRuntime=Descargar .NET Desktop Runtime 10
en.OpenRuntime=Download .NET Desktop Runtime 10
es.ReqBrowserFound=%1: instalado.
en.ReqBrowserFound=%1: installed.
es.ReqBrowserMissing=%1: no encontrado. Se registra igual, por si lo instalás después.
en.ReqBrowserMissing=%1: not found. It is registered anyway, in case you install it later.
es.ReqPolicyBlocked=ATENCIÓN: una directiva del equipo impide en %1 los hosts de Native Messaging por usuario. Voca no va a poder conectarse en ese navegador hasta que el administrador lo permita. El instalador no cambia directivas.
en.ReqPolicyBlocked=WARNING: a computer policy blocks per-user Native Messaging hosts in %1. Voca will not be able to connect in that browser until the administrator allows it. The installer does not change policies.
es.ReqHostNone=%1: sin registro previo de Voca. Se registra esta instalación.
en.ReqHostNone=%1: no previous Voca registration. This installation will be registered.
es.ReqHostOurs=%1: ya apunta a esta instalación. Se actualiza.
en.ReqHostOurs=%1: already points to this installation. It will be updated.
es.ReqHostOrphan=%1: el registro anterior apunta a un archivo que ya no existe (%2). Se reemplaza.
en.ReqHostOrphan=%1: the previous registration points to a file that no longer exists (%2). It will be replaced.
es.ReqHostOther=%1: usa otra instalación de Voca (%2). Te vamos a preguntar si la reemplazás.
en.ReqHostOther=%1: uses another Voca installation (%2). You will be asked whether to replace it.
es.ReqInstallNew=Instalación nueva en %1.
en.ReqInstallNew=New installation in %1.
es.ReqInstallUpgrade=Actualización de Voca %1 a %2 en %3.
en.ReqInstallUpgrade=Update from Voca %1 to %2 in %3.
es.ReqInstallRepair=Reinstalación de Voca %1 en %2.
en.ReqInstallRepair=Reinstall of Voca %1 in %2.
es.ReqData=Tus datos (%1) no se modifican.
en.ReqData=Your data (%1) is not modified.
es.ReqDataCustom=VOCA_LYRICS_DIRECTORY apunta a %1. El instalador no la toca.
en.ReqDataCustom=VOCA_LYRICS_DIRECTORY points to %1. The installer does not touch it.
es.ReadyHostRegister=%1: se registra esta instalación.
en.ReadyHostRegister=%1: this installation will be registered.
es.ReadyHostKeep=%1: se mantiene la otra instalación (%2).
en.ReadyHostKeep=%1: the other installation is kept (%2).
es.ConfirmReplaceHost=%1 está usando otra instalación de Voca:%n%n%2%n%nSi continuás, %1 pasa a usar esta instalación y solo la extensión oficial de Chrome Web Store podrá conectarse. Una extensión cargada en modo desarrollador deja de conectarse. La otra carpeta no se borra.%n%n¿Reemplazar el registro de %1?
en.ConfirmReplaceHost=%1 is using another Voca installation:%n%n%2%n%nIf you continue, %1 will use this installation and only the official Chrome Web Store extension will be able to connect. An extension loaded in developer mode will stop connecting. The other folder is not deleted.%n%nReplace the %1 registration?
es.DirInsideData=No se puede instalar en la carpeta de datos de Voca (%1) ni dentro de ella. Elegí otra carpeta.
en.DirInsideData=Voca cannot be installed in its data folder (%1) or inside it. Choose another folder.
es.DirContainsData=La carpeta elegida contiene la carpeta de datos de Voca (%1). Elegí una carpeta propia para Voca, por ejemplo %2.
en.DirContainsData=The selected folder contains the Voca data folder (%1). Choose a dedicated folder for Voca, for example %2.
es.DirRoot=Elegí una carpeta, no la raíz de una unidad.
en.DirRoot=Choose a folder, not the root of a drive.
es.DirNotWritable=Tu usuario no puede escribir en %1. Elegí una carpeta dentro de tu perfil, por ejemplo %2.
en.DirNotWritable=Your user cannot write to %1. Choose a folder inside your profile, for example %2.
es.Downgrade=Ya está instalada una versión más nueva de Voca (%1). Este instalador es de la versión %2.%n%nPara no perder cambios, primero desinstalá la versión instalada desde Configuración > Aplicaciones.
en.Downgrade=A newer version of Voca (%1) is already installed. This installer is version %2.%n%nTo avoid losing changes, first uninstall the installed version from Settings > Apps.
es.VocaRunning=Voca está abierta. Para continuar hay que cerrarla. El navegador la vuelve a abrir cuando hagas clic en el icono de Voca.%n%n¿Cerrar Voca ahora?
en.VocaRunning=Voca is open. It has to be closed to continue. The browser opens it again when you click the Voca icon.%n%nClose Voca now?
es.VocaStillRunning=No se pudo cerrar Voca. Cerrá su ventana y volvé a intentarlo.
en.VocaStillRunning=Voca could not be closed. Close its window and try again.
es.RegistrationFailed=No se pudo completar el registro de Voca en el navegador. %1
en.RegistrationFailed=Voca could not finish browser registration. %1
es.Recovered=Se verificaron el manifiesto y los valores anteriores de Native Messaging.
en.Recovered=The previous Native Messaging manifest and registry values were verified.
es.Partial=Recuperación parcial de Native Messaging. Revisá el registro de Setup, cerrá Voca y volvé a ejecutar el instalador de la instalación que querés usar.
en.Partial=Partial Native Messaging recovery. Check the Setup log, close Voca and rerun the installer for the installation you want to use.
es.UnsafeDir=No se pudo verificar la ruta %1. Elegí una carpeta local absoluta sin enlaces ni redirecciones y revisá VOCA_LYRICS_DIRECTORY.
en.UnsafeDir=Could not verify %1. Choose an absolute local folder without links or redirection and check VOCA_LYRICS_DIRECTORY.
es.SharedDir=Elegí una carpeta vacía o la carpeta de la instalación registrada de Voca. Para cambiar de ubicación, desinstalá primero la versión anterior.
en.SharedDir=Choose an empty folder or the registered Voca installation folder. To move Voca, uninstall the previous version first.
es.HostChanged=El registro o el destino cambió o no pudo verificarse. Revisá la instalación y volvé a intentarlo.
en.HostChanged=The registration or destination changed or could not be verified. Check the installation and try again.
es.ManifestBlocked=No se pudo verificar, respaldar o retirar el manifiesto de Voca. Comprobá los permisos y cerrá los programas que lo estén usando.
en.ManifestBlocked=Could not verify, back up or remove the Voca manifest. Check permissions and close programs using it.
es.ResultCaption=Instalación completada
en.ResultCaption=Installation complete
es.ResultDescription=Voca Desktop quedó instalado y registrado.
en.ResultDescription=Voca Desktop is installed and registered.
es.ResultFailed=Registro incompleto. Volvé a ejecutar el instalador para reparar Voca.
en.ResultFailed=Registration incomplete. Run the installer again to repair Voca.
es.ResultFolder=Carpeta: %1
en.ResultFolder=Folder: %1
es.ResultManifest=Manifiesto de Native Messaging: %1
en.ResultManifest=Native Messaging manifest: %1
es.ResultOrigin=Extensión autorizada: %1
en.ResultOrigin=Authorized extension: %1
es.ResultRegistered=%1: registrado y verificado.
en.ResultRegistered=%1: registered and verified.
es.ResultKept=%1: se mantuvo la otra instalación (%2). Podés volver a ejecutar este instalador para cambiarlo.
en.ResultKept=%1: the other installation was kept (%2). You can run this installer again to change it.
es.ResultData=Tus datos en %1 no se modificaron.
en.ResultData=Your data in %1 was not modified.
es.ExtensionCaption=Agregar la extensión
en.ExtensionCaption=Add the extension
es.ExtensionDescription=Voca necesita su extensión en Chrome o Edge.
en.ExtensionDescription=Voca needs its extension in Chrome or Edge.
es.ExtensionAvailable=1. Abrí la ficha de Voca en Chrome Web Store y elegí «Agregar a Chrome». En Edge, permití primero las extensiones de otras tiendas.%n2. La extensión abre una pantalla que explica qué lee del reproductor. Aceptala o rechazala: sin aceptarla no lee nada.%n3. Abrí YouTube Music y reproducí una canción. Voca Desktop se abre y, la primera vez, te pregunta qué servicios externos puede consultar.%n%nInstrucciones completas: %1
en.ExtensionAvailable=1. Open the Voca listing on the Chrome Web Store and choose "Add to Chrome". In Edge, first allow extensions from other stores.%n2. The extension opens a screen that explains what it reads from the player. Accept or decline it: it reads nothing until you accept.%n3. Open YouTube Music and play a song. Voca Desktop opens and, the first time, asks which external services it may query.%n%nFull instructions: %1
es.ExtensionPending=La extensión de Voca todavía no está publicada en Chrome Web Store: su publicación está pendiente. Cuando esté disponible, el enlace va a aparecer en %1.%n%nVoca Desktop ya quedó instalado y registrado para la extensión oficial, así que no vas a tener que volver a ejecutar este instalador. Cuando la agregues:%n%n1. La extensión abre una pantalla que explica qué lee del reproductor. Aceptala o rechazala: sin aceptarla no lee nada.%n2. Abrí YouTube Music y reproducí una canción. Voca Desktop se abre y, la primera vez, te pregunta qué servicios externos puede consultar.%n%nPodés finalizar la instalación normalmente.
en.ExtensionPending=The Voca extension is not yet published on the Chrome Web Store: its publication is pending. When it is available, the link will appear at %1.%n%nVoca Desktop is already installed and registered for the official extension, so you will not need to run this installer again. When you add it:%n%n1. The extension opens a screen that explains what it reads from the player. Accept or decline it: it reads nothing until you accept.%n2. Open YouTube Music and play a song. Voca Desktop opens and, the first time, asks which external services it may query.%n%nYou can finish the installation normally.
es.OpenStore=Abrir Voca en Chrome Web Store
en.OpenStore=Open Voca on the Chrome Web Store
es.OpenSite=Abrir voca.lacasadelplan.com.ar
en.OpenSite=Open voca.lacasadelplan.com.ar
es.UninstallDataInstruction=¿Qué hacemos con tus datos de Voca?
en.UninstallDataInstruction=What should we do with your Voca data?
es.UninstallDataText=Carpeta: %1%n%nIncluye las letras descargadas o vinculadas, sus ajustes de sincronización, las preferencias de apariencia y de privacidad, el tamaño de la ventana y la sesión guardada.%n%nLos archivos .lrc originales que vinculaste desde otras carpetas no se tocan. Borrar la sesión guardada no elimina tu cuenta ni garantiza que la sesión se cierre en el servidor: para eso, cerrá sesión en Voca antes de desinstalar.
en.UninstallDataText=Folder: %1%n%nIt contains downloaded or linked lyrics, their sync adjustments, appearance and privacy preferences, the window size and the saved session.%n%nOriginal .lrc files you linked from other folders are not touched. Deleting the saved session does not delete your account or guarantee that the session is closed on the server: to do that, sign out in Voca before uninstalling.
es.UninstallKeepData=Conservar mis datos%nRecomendado. Si volvés a instalar Voca, sigue todo como estaba.
en.UninstallKeepData=Keep my data%nRecommended. If you install Voca again, everything stays as it was.
es.UninstallDeleteData=Borrar mis datos de Voca%nSe borran solo los archivos que crea Voca. No se puede deshacer.
en.UninstallDeleteData=Delete my Voca data%nOnly files created by Voca are deleted. This cannot be undone.
es.UninstallDataDeleted=Se borraron tus datos de Voca en %1.
en.UninstallDataDeleted=Your Voca data in %1 was deleted.
es.UninstallDataPartial=Se conservaron algunos o todos los archivos de %1 por seguridad o porque no se pudieron borrar.
en.UninstallDataPartial=Some or all files in %1 were kept for safety or could not be deleted.
es.UninstallCustomData=VOCA_LYRICS_DIRECTORY apunta a %1. Esa carpeta no se tocó.
en.UninstallCustomData=VOCA_LYRICS_DIRECTORY points to %1. That folder was not touched.
es.UninstallHostKept=Se conservó el registro de %1 porque apunta a otra instalación o no se pudo quitar con seguridad.
en.UninstallHostKept=The registration for %1 was kept because it points elsewhere or could not be safely removed.

[Files]
; appsettings.json es configuración de la instalación y puede contener restricciones administrativas
; (VocaCloud.Enabled, Lrclib.Enabled, Privacy.AutoSearch): si existe, no se reemplaza. Ver installer\README.md.
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Excludes: "appsettings.json"; Flags: ignoreversion recursesubdirs createallsubdirs touch
Source: "{#PayloadDir}\appsettings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist touch
Source: "assets\voca.ico"; DestDir: "{app}"; Flags: ignoreversion touch

#if StoreUrl != ""
[Run]
Filename: "{#StoreUrl}"; Description: "{cm:OpenStore}"; Flags: postinstall shellexec nowait skipifsilent
#endif

[Code]
const
  HostName = '{#HostName}';
  ExtensionOrigin = 'chrome-extension://{#ExtensionId}/';
  RegRoot = '{#RegRoot}';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#AppIdGuid}' + '}_is1';
  AppVersionText = '{#AppVersion}';
  RuntimeMode = '{#RuntimeMode}';
  RuntimeVersion = '{#RuntimeVersion}';
  StoreUrl = '{#StoreUrl}';
  SiteUrl = '{#SiteUrl}';
  RuntimeUrl = '{#RuntimeUrl}';
  ATTR_DIRECTORY = $10;
  ATTR_REPARSE = $400;
  HOST_UNKNOWN = -1;
  HOST_NONE = 0;
  HOST_OURS = 1;
  HOST_ORPHAN = 2;
  HOST_OTHER = 3;

type
  TBrowserHost = record
    Browser: String;   // Nombre visible.
    Vendor: String;    // Google\Chrome o Microsoft\Edge.
    Policy: String;    // Clave de directivas del navegador (solo lectura).
    AppPath: String;   // Ejecutable en App Paths, para informar si está instalado.
    HadKey: Boolean;
    HadValue: Boolean; // Había una clave antes de instalar.
    OldValue: String;  // Valor anterior, para restaurarlo si la instalación falla.
    State: Integer;
    OtherExe: String;
    ExternalBytes: AnsiString; // Manifiesto alternativo, nunca se escribe ni se borra.
    Decided: Boolean;
    Replace: Boolean;  // Escribir la clave de este navegador.
    Written: Boolean;  // La clave se modificó en esta ejecución.
  end;

var
  Hosts: array of TBrowserHost;
  LegalPage, ExtensionPage: TWizardPage;
  RequirementsPage, ResultPage: TWizardPage;
  RequirementsMemo, ResultMemo: TNewMemo;
  RuntimeButton: TNewButton;
  PreviousVersion: String;
  ManifestBackup, NewManifest: AnsiString;
  PreparedDir, DecisionDir, PreviousDir, FailureText: String;
  BackupTaken, ManifestCreated, Preparing, RegistrationFailed, RecoveryFailed: Boolean;
  DeleteUserData, UserDataPartial, UserDataDeleted: Boolean;
  UninstallNotes: String;

// ---------------------------------------------------------------- utilidades

// Parámetros sin valor (/ALLOWDOWNGRADE, /REPLACENATIVEHOST, /DELETEUSERDATA), en Setup y en Uninstall.
function HasParam(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/' + Name) = 0 then Result := True;
end;

function HostKey(const Vendor: String): String;
begin
  Result := RegRoot + '\' + Vendor + '\NativeMessagingHosts\' + HostName;
end;

function DataRoot: String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandConstant('{#DataRoot}'));
end;

function SamePath(const A, B: String): Boolean;
begin
  Result := CompareText(RemoveBackslashUnlessRoot(ExpandFileName(A)),
    RemoveBackslashUnlessRoot(ExpandFileName(B))) = 0;
end;

function IsInsideDir(const Child, Parent: String): Boolean;
begin
  Result := CompareText(Copy(AddBackslash(Child), 1, Length(AddBackslash(Parent))), AddBackslash(Parent)) = 0;
end;

function Overlap(const A, B: String): Boolean;
begin
  Result := IsInsideDir(A, B) or IsInsideDir(B, A);
end;

function ManifestFile(const Dir: String): String;
begin
  Result := AddBackslash(Dir) + HostName + '.json';
end;

function WinAttributes(Path: String): Integer;
  external 'GetFileAttributesW@kernel32.dll stdcall';
function OpenDirectory(Path: String; Access, Share, Security, Disposition, Flags, Template: Cardinal): Integer;
  external 'CreateFileW@kernel32.dll stdcall';
function FinalPath(Handle: Integer; Buffer: String; Size, Flags: Cardinal): Cardinal;
  external 'GetFinalPathNameByHandleW@kernel32.dll stdcall';
function CloseHandle(Handle: Integer): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';
function DriveType(Root: String): Cardinal;
  external 'GetDriveTypeW@kernel32.dll stdcall';

// No confundir acceso denegado, vínculos rotos ni errores de E/S con ausencia.
function Missing(const Path: String): Boolean;
var
  Code: Integer;
begin
  Result := WinAttributes(Path) = -1;
  if not Result then exit;
  Code := DLLGetLastError;
  Result := (Code = 2) or (Code = 3);
end;

function IsReparsePoint(const Path: String): Boolean;
begin
  Result := (WinAttributes(Path) and ATTR_REPARSE) <> 0;
end;

function AbsoluteLocal(const Path: String): Boolean;
begin
  Result := (Length(Path) >= 3) and (Path[2] = ':') and (Path[3] = '\') and
    (Pos(':', Copy(Path, 3, Length(Path))) = 0) and (DriveType(Copy(Path, 1, 3)) = 3);
end;

// Verifica cada componente existente y compara el nombre final de Windows con el solicitado.
// Se rechazan también alias cortos y unidades sustituidas. El sufijo inexistente se valida sin crearlo.
function SafeDirectory(const Path: String; CheckWrite: Boolean; var Normal: String): Boolean;
var
  Part, Existing, Buffer: String;
  I, Start, Attr, Handle, Access: Integer;
  Size: Cardinal;
begin
  Result := False;
  if not AbsoluteLocal(Path) then exit;
  Normal := RemoveBackslashUnlessRoot(ExpandFileName(Path));
  Existing := Copy(Normal, 1, 3);
  Start := 4;
  for I := 4 to Length(Normal) + 1 do
    if (I > Length(Normal)) or (Normal[I] = '\') then
    begin
      Part := Copy(Normal, Start, I - Start);
      if (Part = '') or (Trim(Part) <> Part) or (Part[Length(Part)] = '.') then exit;
      Start := I + 1;
      Part := Copy(Normal, 1, I - 1);
      Attr := WinAttributes(Part);
      if Attr = -1 then
      begin
        if not Missing(Part) then exit;
      end
      else
      begin
        if (Attr and (ATTR_DIRECTORY or ATTR_REPARSE)) <> ATTR_DIRECTORY then exit;
        Existing := Part;
      end;
    end;
  Access := 0;
  if CheckWrite then
  begin
    if Existing = Normal then Access := 3  // listar y agregar archivos
    else Access := 4;                     // agregar subcarpeta
  end;
  Handle := OpenDirectory(Existing, Access, 7, 0, 3, $02000000, 0);
  if Handle = -1 then exit;
  try
    Buffer := StringOfChar(' ', 32768);
    Size := FinalPath(Handle, Buffer, Length(Buffer), 0);
    Result := (Size > 4) and (Size < Length(Buffer)) and
      (CompareText(Copy(Buffer, 1, Size), '\\?\' + Existing) = 0);
  finally
    CloseHandle(Handle);
  end;
end;

// Chr solo admite 0-255: wsprintfW con %c arma cualquier unidad UTF-16 (los pares sustitutos llegan por separado).
function wsprintfW(Buffer: String; Format: String; Code: Integer): Integer; external 'wsprintfW@user32.dll cdecl';

function CodeToChar(Code: Integer): String;
var
  Buffer: String;
begin
  Buffer := StringOfChar(' ', 4);
  Result := Copy(Buffer, 1, wsprintfW(Buffer, '%c', Code));
end;

// JSON solo con ASCII: comillas, barras y control escapados, y todo carácter fuera de ASCII como \uXXXX
// (los pares sustitutos quedan como dos escapes, que es JSON válido). Así el archivo no depende de la
// codificación y las rutas con espacios o caracteres Unicode llegan intactas al navegador.
function JsonEscape(const S: String): String;
var
  I, Code: Integer;
begin
  Result := '';
  for I := 1 to Length(S) do
  begin
    Code := Ord(S[I]);
    if S[I] = '"' then Result := Result + '\"'
    else if S[I] = '\' then Result := Result + '\\'
    else if (Code < 32) or (Code > 126) then Result := Result + '\u' + Format('%.4x', [Code])
    else Result := Result + S[I];
  end;
end;

// Lee el valor de texto de una propiedad de primer nivel. Alcanza para manifiestos de Native Messaging.
function JsonReadString(const Json, Name: String; var Value: String): Boolean;
var
  I, N, Code: Integer;
  C: String;
begin
  Result := False;
  Value := '';
  I := Pos('"' + Name + '"', Json);
  if I = 0 then exit;
  I := I + Length(Name) + 2;
  N := Length(Json);
  while (I <= N) and ((Json[I] = ' ') or (Json[I] = #9) or (Json[I] = #13) or (Json[I] = #10)) do I := I + 1;
  if (I > N) or (Json[I] <> ':') then exit;
  I := I + 1;
  while (I <= N) and ((Json[I] = ' ') or (Json[I] = #9) or (Json[I] = #13) or (Json[I] = #10)) do I := I + 1;
  if (I > N) or (Json[I] <> '"') then exit;
  I := I + 1;
  while I <= N do
  begin
    C := Json[I];
    if C = '"' then
    begin
      Result := True;
      exit;
    end;
    if C = '\' then
    begin
      if I + 1 > N then exit;
      I := I + 1;
      C := Json[I];
      if C = 'u' then
      begin
        if I + 4 > N then exit;
        Code := StrToIntDef('$' + Copy(Json, I + 1, 4), -1);
        if Code < 0 then exit;
        Value := Value + CodeToChar(Code);
        I := I + 4;
      end
      else if C = 'n' then Value := Value + #10
      else if C = 'r' then Value := Value + #13
      else if C = 't' then Value := Value + #9
      else if (C = 'b') or (C = 'f') then exit
      else Value := Value + C;
    end
    else
      Value := Value + C;
    I := I + 1;
  end;
end;

// Leer solo REG_SZ, sin expandir variables ni tratar un error de permisos como valor ausente.
function QueryValue(Key: Cardinal; SubKey, Name: String; Flags, Kind: Cardinal;
  Buffer: String; var Size: Cardinal): Integer;
  external 'RegGetValueW@advapi32.dll stdcall';

function HostSnapshot(const Vendor: String; var Present: Boolean; var Value: String): Boolean;
var
  Buffer: String;
  Size: Cardinal;
  Status: Integer;
begin
  Buffer := StringOfChar(' ', 32768);
  Size := Length(Buffer) * 2;
  Status := QueryValue($80000001, HostKey(Vendor), '', $10002, 0, Buffer, Size);
  Present := Status = 0;
  Value := '';
  Result := Status = 2;
  if not Present then
  begin
    Result := Result and not RegValueExists(HKCU32, HostKey(Vendor), '');
    exit;
  end;
  Value := Copy(Buffer, 1, Size div 2 - 1);
  Result := (Size >= 2) and (Pos(#0, Value) = 0) and
    RegQueryStringValue(HKCU32, HostKey(Vendor), '', Buffer) and (Value = Buffer);
end;

function MatchesHost(const Vendor: String; Present: Boolean; const Expected: String): Boolean;
var
  Found: Boolean;
  Value: String;
begin
  Result := HostSnapshot(Vendor, Found, Value) and (Present = Found) and (Expected = Value);
end;

function HostValueIs(const Vendor, Expected: String): Boolean;
begin
  Result := MatchesHost(Vendor, True, Expected);
end;

function PolicyBlocksUserHosts(const PolicyKey: String): Boolean;
var
  Value: Cardinal;
begin
  Result := (RegQueryDWordValue(HKLM, PolicyKey, 'NativeMessagingUserLevelHosts', Value) and (Value = 0)) or
    (RegQueryDWordValue(HKCU, PolicyKey, 'NativeMessagingUserLevelHosts', Value) and (Value = 0));
end;

function BrowserInstalled(const AppPath: String): Boolean;
var
  Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\App Paths\' + AppPath;
  Result := RegKeyExists(HKCU, Key) or RegKeyExists(HKLM64, Key) or RegKeyExists(HKLM32, Key);
end;

function HasDesktopRuntime10: Boolean;
var
  Rec: TFindRec;
  Root: String;
begin
  Result := False;
  if not RegQueryStringValue(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', Root) then
    Root := ExpandConstant('{commonpf64}\dotnet');
  if FindFirst(AddBackslash(Root) + 'shared\Microsoft.WindowsDesktop.App\10.*', Rec) then
  begin
    try
      repeat
        if (Rec.Attributes and ATTR_DIRECTORY) <> 0 then Result := True;
      until Result or not FindNext(Rec);
    finally
      FindClose(Rec);
    end;
  end;
end;

procedure OpenUrl(const Url: String);
var
  Code: Integer;
begin
  ShellExec('open', Url, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

procedure OpenPrivacy(Sender: TObject); begin OpenUrl(SiteUrl + '/privacy'); end;
procedure OpenTerms(Sender: TObject); begin OpenUrl(SiteUrl + '/terms'); end;
procedure OpenRuntime(Sender: TObject); begin OpenUrl(RuntimeUrl); end;
procedure OpenStore(Sender: TObject); begin OpenUrl(StoreUrl); end;
procedure OpenSite(Sender: TObject); begin OpenUrl(SiteUrl); end;

// ---------------------------------------------------------------- procesos de Voca

// Procesos Voca.exe que se ejecutan desde Dir. Las instalaciones de otras carpetas y cualquier otro
// programa (incluidos Chrome y Edge) quedan fuera.
function VocaProcessIds(const Dir: String; var Pids: TArrayOfString): Boolean;
var
  Locator, Service, Items, Item: Variant;
  I, Count, Pid: Integer;
  Path: String;
begin
  Result := False;
  SetArrayLength(Pids, 0);
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery('SELECT ProcessId, ExecutablePath FROM Win32_Process WHERE Name = ''Voca.exe''');
    Count := Items.Count;
    for I := 0 to Count - 1 do
    begin
      Item := Items.ItemIndex(I);
      if VarIsNull(Item.ExecutablePath) then exit;
      Path := Item.ExecutablePath;
      if SamePath(Path, AddBackslash(Dir) + 'Voca.exe') then
      begin
        SetArrayLength(Pids, GetArrayLength(Pids) + 1);
        Pid := Item.ProcessId;
        Pids[GetArrayLength(Pids) - 1] := IntToStr(Pid);
      end;
    end;
    Result := True;
  except
    Log('No se pudo consultar los procesos de Voca: ' + GetExceptionMessage);
  end;
end;

// Cierra Voca pidiéndole a su ventana que se cierre (taskkill sin /F envía WM_CLOSE): guarda la posición
// de la ventana y termina como si la persona la hubiera cerrado. Nunca fuerza el cierre.
function CloseVoca(const Dir: String; Silent: Boolean): Boolean;
var
  Pids: TArrayOfString;
  I, Code, Waited: Integer;
begin
  Result := False;
  if not VocaProcessIds(Dir, Pids) then exit;
  Result := GetArrayLength(Pids) = 0;
  if Result then exit;
  if not Silent then
    if MsgBox(CustomMessage('VocaRunning'), mbConfirmation, MB_YESNO) <> IDYES then exit;
  for I := 0 to GetArrayLength(Pids) - 1 do
  begin
    Log('Cerrando Voca, proceso ' + Pids[I]);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/FI "IMAGENAME eq Voca.exe" /PID ' + Pids[I], '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
  Waited := 0;
  repeat
    Sleep(250);
    Waited := Waited + 250;
    Result := VocaProcessIds(Dir, Pids) and (GetArrayLength(Pids) = 0);
  until Result or (Waited >= 10000);
  if not Result then Log('Voca sigue abierta después de pedirle que se cierre.');
end;

// ---------------------------------------------------------------- instalación anterior y Native Messaging

procedure InitHosts;
begin
  SetArrayLength(Hosts, 2);
  Hosts[0].Browser := 'Google Chrome';
  Hosts[0].Vendor := 'Google\Chrome';
  Hosts[0].Policy := 'SOFTWARE\Policies\Google\Chrome';
  Hosts[0].AppPath := 'chrome.exe';
  Hosts[1].Browser := 'Microsoft Edge';
  Hosts[1].Vendor := 'Microsoft\Edge';
  Hosts[1].Policy := 'SOFTWARE\Policies\Microsoft\Edge';
  Hosts[1].AppPath := 'msedge.exe';
end;

// Los manifiestos alternativos que lanzan el mismo ejecutable se deshabilitan cambiando
// el valor predeterminado, sin editar el archivo externo. Ante una lectura dudosa se cancela.
function ClassifyHost(const Dir: String; var Host: TBrowserHost): Integer;
var
  Value, Exe, Checked: String;
begin
  Result := HOST_UNKNOWN;
  Host.OtherExe := '';
  Host.ExternalBytes := '';
  Host.HadKey := RegKeyExists(HKCU64, HostKey(Host.Vendor));
  if not HostSnapshot(Host.Vendor, Host.HadValue, Host.OldValue) then exit;
  Value := Host.OldValue;
  if not Host.HadValue then Result := HOST_NONE
  else if Value = '' then Result := HOST_ORPHAN
  else if not AbsoluteLocal(Value) or not SafeDirectory(ExtractFileDir(Value), False, Checked) then exit
  else if SamePath(Value, ManifestFile(Dir)) then Result := HOST_OURS
  else if Missing(Value) then Result := HOST_ORPHAN
  else
  begin
    if IsReparsePoint(Value) or not LoadStringFromFile(Value, Host.ExternalBytes) or
      not JsonReadString(UTF8Decode(Host.ExternalBytes), 'path', Exe) or (Exe = '') then exit;
    if ExtractFileDrive(Exe) = '' then Exe := ExpandFileName(AddBackslash(ExtractFileDir(Value)) + Exe);
    if not AbsoluteLocal(Exe) or not SafeDirectory(ExtractFileDir(Exe), False, Checked) then exit;
    if SamePath(Exe, AddBackslash(Dir) + 'Voca.exe') then Result := HOST_OURS
    else if Missing(Exe) then Result := HOST_ORPHAN
    else if not IsReparsePoint(Exe) and FileExists(Exe) then
    begin
      Host.OtherExe := Exe;
      Result := HOST_OTHER;
    end;
  end;
end;

procedure ClassifyHosts(const Dir: String);
var
  I: Integer;
  Before: TBrowserHost;
begin
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    Before := Hosts[I];
    Hosts[I].State := ClassifyHost(Dir, Hosts[I]);
    if (Dir <> DecisionDir) or (Before.State <> Hosts[I].State) or
      (Before.OldValue <> Hosts[I].OldValue) or (Before.OtherExe <> Hosts[I].OtherExe) or
      (Before.ExternalBytes <> Hosts[I].ExternalBytes) or (Before.HadValue <> Hosts[I].HadValue) then Hosts[I].Decided := False;
    Log(Format('Native Messaging %s: estado %d, valor anterior "%s"', [Hosts[I].Browser, Hosts[I].State, Hosts[I].OldValue]));
  end;
  DecisionDir := Dir;
end;

// Decide qué claves se escriben. Otra instalación válida solo se reemplaza con confirmación expresa; en modo
// silencioso, solo con /REPLACENATIVEHOST. Nunca se borra la otra carpeta.
procedure DecideHosts;
var
  I: Integer;
begin
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    if Hosts[I].Decided then continue;
    if Hosts[I].State = HOST_UNKNOWN then Hosts[I].Replace := False
    else if Hosts[I].State <> HOST_OTHER then
      Hosts[I].Replace := True
    else if WizardSilent then
      Hosts[I].Replace := HasParam('REPLACENATIVEHOST')
    else
      Hosts[I].Replace := MsgBox(FmtMessage(CustomMessage('ConfirmReplaceHost'), [Hosts[I].Browser, Hosts[I].OtherExe]),
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    Hosts[I].Decided := True;
    Log(Format('Native Messaging %s: reemplazar=%d', [Hosts[I].Browser, Ord(Hosts[I].Replace)]));
  end;
end;

function WriteHostValue(const Vendor, Value: String): Boolean;
begin
  Result := RegWriteStringValue(HKCU64, HostKey(Vendor), '', Value);
end;

function RemoveHostValue(const Vendor, Expected: String; RemoveEmpty: Boolean): Boolean;
begin
  Result := HostValueIs(Vendor, Expected) and RegDeleteValue(HKCU64, HostKey(Vendor), '');
  if not Result then exit;
  if RemoveEmpty then RegDeleteKeyIfEmpty(HKCU64, HostKey(Vendor));
  Result := MatchesHost(Vendor, False, '');
end;

function SameBytes(const Path: String; const Expected: AnsiString): Boolean;
var
  Raw: AnsiString;
begin
  Result := not IsReparsePoint(Path) and LoadStringFromFile(Path, Raw) and (Raw = Expected);
end;

function ExternalUnchanged(I: Integer): Boolean;
var
  Checked: String;
begin
  Result := True;
  if Hosts[I].ExternalBytes <> '' then
    Result := SafeDirectory(ExtractFileDir(Hosts[I].OldValue), False, Checked) and
      SameBytes(Hosts[I].OldValue, Hosts[I].ExternalBytes)
  else if (Hosts[I].State = HOST_ORPHAN) and (Hosts[I].OldValue <> '') then
    Result := Missing(Hosts[I].OldValue);
end;

function OriginalHost(I: Integer): Boolean;
begin
  Result := MatchesHost(Hosts[I].Vendor, Hosts[I].HadValue, Hosts[I].OldValue) and ExternalUnchanged(I);
end;

function CheckHosts: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].Written then
    begin
      if not HostValueIs(Hosts[I].Vendor, ManifestFile(PreparedDir)) or not ExternalUnchanged(I) then exit;
    end
    else if not OriginalHost(I) then exit;
  Result := True;
end;

function RestoreHosts: Boolean;
var
  I: Integer;
  Ok: Boolean;
begin
  Result := True;
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    Ok := OriginalHost(I);
    if not Ok and Hosts[I].Written and HostValueIs(Hosts[I].Vendor, ManifestFile(PreparedDir)) then
    begin
      if Hosts[I].HadValue then Ok := ExternalUnchanged(I) and WriteHostValue(Hosts[I].Vendor, Hosts[I].OldValue)
      else Ok := RemoveHostValue(Hosts[I].Vendor, ManifestFile(PreparedDir), not Hosts[I].HadKey);
    end;
    if not Ok or not OriginalHost(I) then
    begin
      Log('No se pudo restaurar o verificar el registro, posible cambio concurrente: ' + Hosts[I].Browser);
      Result := False;
    end;
    Hosts[I].Written := False;
  end;
end;

// El archivo temporal se crea en el mismo volumen. MoveFileW nunca reemplaza un destino concurrente.
function TempFile(Dir, Prefix: String; Unique: Cardinal; Buffer: String): Cardinal;
  external 'GetTempFileNameW@kernel32.dll stdcall';
function PublishFile(Source, Dest: String): Boolean;
  external 'MoveFileW@kernel32.dll stdcall';

function PublishManifest(const Dir: String; const Bytes: AnsiString): Boolean;
var
  Temp: String;
begin
  Result := False;
  Temp := StringOfChar(' ', 261);
  if TempFile(Dir, 'voc', 0, Temp) = 0 then exit;
  Temp := Copy(Temp, 1, Pos(#0, Temp) - 1);
  try
    Result := SaveStringToFile(Temp, Bytes, False) and SameBytes(Temp, Bytes) and
      PublishFile(Temp, ManifestFile(Dir));
  finally
    if not Result then DeleteFile(Temp);
  end;
end;

function OwnManifest(const Dir: String; var Raw: AnsiString): Boolean;
var
  Exe, Name: String;
begin
  Result := not IsReparsePoint(ManifestFile(Dir)) and LoadStringFromFile(ManifestFile(Dir), Raw) and
    JsonReadString(UTF8Decode(Raw), 'name', Name) and (Name = HostName) and
    JsonReadString(UTF8Decode(Raw), 'path', Exe) and AbsoluteLocal(Exe) and
    SamePath(Exe, AddBackslash(Dir) + 'Voca.exe');
end;

function RemoveManifestForUpdate(const Dir: String): Boolean;
var
  Path: String;
begin
  Path := ManifestFile(Dir);
  Result := Missing(Path);
  if Result then exit;
  if not OwnManifest(Dir, ManifestBackup) or not SameBytes(Path, ManifestBackup) then exit;
  if not DeleteFile(Path) then exit;
  BackupTaken := True;
  Result := Missing(Path);
  if Result then Log('Manifiesto retirado y ausencia verificada.');
end;

function RestoreManifest(const Dir: String): Boolean;
var
  Path, Checked: String;
begin
  Result := False;
  if not SafeDirectory(Dir, False, Checked) then exit;
  Path := ManifestFile(Dir);
  if BackupTaken and SameBytes(Path, ManifestBackup) then
  begin
    Result := True;
    exit;
  end;
  if ManifestCreated and not Missing(Path) then
    if not SameBytes(Path, NewManifest) or not DeleteFile(Path) then exit;
  if not Missing(Path) then exit;
#ifdef TestVariant
  if HasParam('TESTRESTORE') then exit;
#endif
  if BackupTaken then
    Result := PublishManifest(Dir, ManifestBackup) and SameBytes(Path, ManifestBackup)
  else Result := Missing(Path);
end;

function BuildManifest(const Exe: String): String;
begin
  Result := '{' + #13#10 +
    '  "name": "' + HostName + '",' + #13#10 +
    '  "description": "Voca Desktop",' + #13#10 +
    '  "path": "' + JsonEscape(Exe) + '",' + #13#10 +
    '  "type": "stdio",' + #13#10 +
    '  "allowed_origins": [' + #13#10 +
    '    "' + ExtensionOrigin + '"' + #13#10 +
    '  ]' + #13#10 +
    '}' + #13#10;
end;

// El destino no existe hasta terminar la copia. No reescribir valores que ya son correctos.
function RegisterHosts(const Dir: String): String;
var
  I: Integer;
begin
  Result := CustomMessage('HostChanged');
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    if not OriginalHost(I) then exit;
    if not Hosts[I].Replace or (Hosts[I].OldValue = ManifestFile(Dir)) then continue;
#ifdef TestVariant
    if HasParam('TESTWRITE') and (I = 1) then exit;
#endif
    if not WriteHostValue(Hosts[I].Vendor, ManifestFile(Dir)) then exit;
    Hosts[I].Written := True;
    if not HostValueIs(Hosts[I].Vendor, ManifestFile(Dir)) then exit;
  end;
  if CheckHosts and Missing(ManifestFile(Dir)) then Result := '';
end;

function WriteManifest(const Dir: String): String;
var
  Exe, Checked: String;
begin
  Result := CustomMessage('HostChanged');
  if not CheckHosts or not SafeDirectory(Dir, False, Checked) then exit;
  Result := CustomMessage('ResultFailed');
  Exe := AddBackslash(Dir) + 'Voca.exe';
  NewManifest := BuildManifest(Exe);
  if not FileExists(Exe) or IsReparsePoint(Exe) then exit;
#ifdef TestVariant
  if HasParam('TESTMANIFEST') or HasParam('TESTRESTORE') then exit;
#endif
  ManifestCreated := PublishManifest(Dir, NewManifest);
  if ManifestCreated and SameBytes(ManifestFile(Dir), NewManifest) and CheckHosts then Result := '';
end;

// ---------------------------------------------------------------- validaciones

function InstalledVersion: String;
begin
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', Result) then Result := '';
end;

function InstalledDir: String;
begin
  if not RegQueryStringValue(HKCU, UninstallKey, 'Inno Setup: App Path', Result) then Result := '';
end;

// La publicación es plana. Una carpeta no vacía solo sirve para reparar la instalación registrada.
function DedicatedDir(const Dir: String): Boolean;
var
  Rec: TFindRec;
  Upgrade: Boolean;
begin
  Result := False;
  Upgrade := PreviousDir <> '';
  if Upgrade and not SamePath(PreviousDir, Dir) then exit;
  if Missing(Dir) then
  begin
    Result := True;
    exit;
  end;
  if not FindFirst(AddBackslash(Dir) + '*', Rec) then exit;
  try
    repeat
      if (Rec.Name = '.') or (Rec.Name = '..') then continue;
      if not Upgrade or ((Rec.Attributes and (ATTR_REPARSE or ATTR_DIRECTORY)) <> 0) then exit;
      if (CompareText(ExtractFileExt(Rec.Name), '.exe') = 0) and
        (CompareText(Rec.Name, 'Voca.exe') <> 0) and (CompareText(Rec.Name, 'createdump.exe') <> 0) and
        (CompareText(Rec.Name, 'unins000.exe') <> 0) then exit;
    until not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
  Result := not Upgrade or (FileExists(AddBackslash(Dir) + 'unins000.dat') and
    FileExists(AddBackslash(Dir) + 'unins000.exe'));
end;

function ValidateInstallDir(const Dir: String): String;
var
  Target, Data, Custom, Location: String;
begin
  Result := FmtMessage(CustomMessage('UnsafeDir'), [Dir]);
  if not SafeDirectory(Dir, False, Target) or not SafeDirectory(DataRoot, False, Data) then exit;
  if Length(Target) <= 3 then
  begin
    Result := CustomMessage('DirRoot');
    exit;
  end;
  if IsInsideDir(Target, Data) then
  begin
    Result := FmtMessage(CustomMessage('DirInsideData'), [Data]);
    exit;
  end;
  if IsInsideDir(Data, Target) then
  begin
    Result := FmtMessage(CustomMessage('DirContainsData'), [Data, ExpandConstant('{userpf}\Voca')]);
    exit;
  end;
  Location := GetEnv('VOCA_LYRICS_DIRECTORY');
  if Location <> '' then
  begin
    if not SafeDirectory(Location, False, Custom) then exit;
    if Overlap(Target, Custom) then
    begin
      Result := FmtMessage(CustomMessage('DirInsideData'), [Custom]);
      exit;
    end;
  end;
  Result := CustomMessage('HostChanged');
  if (InstalledVersion <> PreviousVersion) or (InstalledDir <> PreviousDir) or
    (RegKeyExists(HKCU, UninstallKey) <> (PreviousDir <> '')) then exit;
  Result := CustomMessage('SharedDir');
  if not DedicatedDir(Target) then exit;
  Result := FmtMessage(CustomMessage('DirNotWritable'), [Dir, ExpandConstant('{userpf}\Voca')]);
  if SafeDirectory(Target, True, Location) then Result := '';
end;

// ---------------------------------------------------------------- asistente

function AddLine(const Text, Line: String): String;
begin
  Result := Text + '• ' + Line + #13#10#13#10;
end;

procedure FillRequirements;
var
  Text, Dir, Version: String;
  I: Integer;
begin
  Dir := WizardDirValue;
  ClassifyHosts(Dir);
  Text := AddLine('', FmtMessage(CustomMessage('ReqWindows'), [GetWindowsVersionString]));
  if RuntimeMode = 'self-contained' then
    Text := AddLine(Text, FmtMessage(CustomMessage('ReqRuntimeIncluded'), [RuntimeVersion]))
  else if HasDesktopRuntime10 then
    Text := AddLine(Text, CustomMessage('ReqRuntimeFound'))
  else
  begin
    Text := AddLine(Text, CustomMessage('ReqRuntimeMissing'));
    RuntimeButton.Visible := True;
  end;
  Version := PreviousVersion;
  if Version = '' then Text := AddLine(Text, FmtMessage(CustomMessage('ReqInstallNew'), [Dir]))
  else if Version = AppVersionText then Text := AddLine(Text, FmtMessage(CustomMessage('ReqInstallRepair'), [Version, Dir]))
  else Text := AddLine(Text, FmtMessage(CustomMessage('ReqInstallUpgrade'), [Version, AppVersionText, Dir]));
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    if BrowserInstalled(Hosts[I].AppPath) then
      Text := AddLine(Text, FmtMessage(CustomMessage('ReqBrowserFound'), [Hosts[I].Browser]))
    else
      Text := AddLine(Text, FmtMessage(CustomMessage('ReqBrowserMissing'), [Hosts[I].Browser]));
    if PolicyBlocksUserHosts(Hosts[I].Policy) then
      Text := AddLine(Text, FmtMessage(CustomMessage('ReqPolicyBlocked'), [Hosts[I].Browser]));
    case Hosts[I].State of
      HOST_UNKNOWN: Text := AddLine(Text, CustomMessage('HostChanged'));
      HOST_NONE: Text := AddLine(Text, FmtMessage(CustomMessage('ReqHostNone'), [Hosts[I].Browser]));
      HOST_OURS: Text := AddLine(Text, FmtMessage(CustomMessage('ReqHostOurs'), [Hosts[I].Browser]));
      HOST_ORPHAN: Text := AddLine(Text, FmtMessage(CustomMessage('ReqHostOrphan'), [Hosts[I].Browser, Hosts[I].OldValue]));
      HOST_OTHER: Text := AddLine(Text, FmtMessage(CustomMessage('ReqHostOther'), [Hosts[I].Browser, Hosts[I].OtherExe]));
    end;
  end;
  Text := AddLine(Text, FmtMessage(CustomMessage('ReqData'), [DataRoot]));
  if GetEnv('VOCA_LYRICS_DIRECTORY') <> '' then
    Text := AddLine(Text, FmtMessage(CustomMessage('ReqDataCustom'), [GetEnv('VOCA_LYRICS_DIRECTORY')]));
  RequirementsMemo.Text := Text;
end;

procedure FillResult;
var
  Text, Dir: String;
  I: Integer;
begin
  Dir := ExpandConstant('{app}');
  Text := '';
  if RegistrationFailed then
  begin
    ResultPage.Caption := CustomMessage('ResultFailed');
    ResultPage.Description := '';
    ResultMemo.Text := FailureText;
    exit;
  end;
  Text := AddLine(Text, FmtMessage(CustomMessage('ResultFolder'), [Dir]));
  Text := AddLine(Text, FmtMessage(CustomMessage('ResultManifest'), [ManifestFile(Dir)]));
  Text := AddLine(Text, FmtMessage(CustomMessage('ResultOrigin'), [ExtensionOrigin]));
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].Replace and HostValueIs(Hosts[I].Vendor, ManifestFile(Dir)) then
      Text := AddLine(Text, FmtMessage(CustomMessage('ResultRegistered'), [Hosts[I].Browser]))
    else
      Text := AddLine(Text, FmtMessage(CustomMessage('ResultKept'), [Hosts[I].Browser, Hosts[I].OtherExe]));
  Text := AddLine(Text, FmtMessage(CustomMessage('ResultData'), [DataRoot]));
  ResultMemo.Text := Text;
end;

function NewMemo(Page: TWizardPage; Top: Integer): TNewMemo;
begin
  Result := TNewMemo.Create(Page);
  Result.Parent := Page.Surface;
  Result.Top := Top;
  Result.Width := Page.SurfaceWidth;
  Result.Height := Page.SurfaceHeight - Top;
  Result.ReadOnly := True;
  Result.WordWrap := True;
  Result.ScrollBars := ssVertical;
end;

function NewButton(Page: TWizardPage; const Caption: String; Top: Integer; Handler: TNotifyEvent): TNewButton;
begin
  Result := TNewButton.Create(Page);
  Result.Parent := Page.Surface;
  Result.Caption := Caption;
  Result.Top := Top;
  Result.Width := ScaleX(260);
  Result.Height := ScaleY(26);
  Result.OnClick := Handler;
end;

function NewText(Page: TWizardPage; const Caption: String): TNewStaticText;
begin
  Result := TNewStaticText.Create(Page);
  Result.Parent := Page.Surface;
  Result.Width := Page.SurfaceWidth;
  Result.WordWrap := True;
  Result.AutoSize := True;
  Result.Caption := Caption;
end;

procedure InitializeWizard;
var
  Text: TNewStaticText;
  Button: TNewButton;
  Top: Integer;
begin
  // 3. Privacidad y términos: solo acceso a los documentos. No hay casilla de aceptación: no es el consentimiento
  // de Voca Desktop ni el de la extensión, que se piden aparte.
  LegalPage := CreateCustomPage(wpInfoBefore, CustomMessage('LegalCaption'), CustomMessage('LegalDescription'));
  Text := NewText(LegalPage, CustomMessage('LegalText'));
  Top := Text.Top + Text.Height + ScaleY(16);
  NewButton(LegalPage, CustomMessage('OpenPrivacy'), Top, @OpenPrivacy);
  NewButton(LegalPage, CustomMessage('OpenTerms'), Top + ScaleY(34), @OpenTerms);

  // 5. Requisitos, después de elegir la carpeta.
  RequirementsPage := CreateCustomPage(wpSelectDir, CustomMessage('RequirementsCaption'), CustomMessage('RequirementsDescription'));
  RuntimeButton := NewButton(RequirementsPage, CustomMessage('OpenRuntime'), 0, @OpenRuntime);
  RuntimeButton.Visible := False;
  RequirementsMemo := NewMemo(RequirementsPage, ScaleY(34));

  // 8. Confirmación y 9. extensión, después de instalar.
  ResultPage := CreateCustomPage(wpInfoAfter, CustomMessage('ResultCaption'), CustomMessage('ResultDescription'));
  ResultMemo := NewMemo(ResultPage, 0);
  ExtensionPage := CreateCustomPage(ResultPage.ID, CustomMessage('ExtensionCaption'), CustomMessage('ExtensionDescription'));
  if StoreUrl <> '' then
  begin
    Text := NewText(ExtensionPage, FmtMessage(CustomMessage('ExtensionAvailable'), [SiteUrl]));
    Button := NewButton(ExtensionPage, CustomMessage('OpenStore'), Text.Top + Text.Height + ScaleY(16), @OpenStore);
  end
  else
  begin
    // Sin una ficha pública verificada no se ofrece ningún enlace a la tienda.
    Text := NewText(ExtensionPage, FmtMessage(CustomMessage('ExtensionPending'), [SiteUrl]));
    Button := NewButton(ExtensionPage, CustomMessage('OpenSite'), Text.Top + Text.Height + ScaleY(16), @OpenSite);
  end;
end;

function InitializeSetup: Boolean;
var
  Installed, Current: Int64;
  I: Integer;
  Argument: String;
begin
  Result := False;
  // Inno puede resolver /DIR relativo contra el directorio actual antes de mostrar el asistente.
  for I := 1 to ParamCount do
  begin
    Argument := ParamStr(I);
    if (CompareText(Copy(Argument, 1, 5), '/DIR=') = 0) and
      not AbsoluteLocal(Copy(Argument, 6, Length(Argument))) then
    begin
      SuppressibleMsgBox(FmtMessage(CustomMessage('UnsafeDir'), [Argument]), mbCriticalError, MB_OK, IDOK);
      exit;
    end;
  end;
  Result := True;
  InitHosts;
  PreviousVersion := InstalledVersion;
  PreviousDir := InstalledDir;
  if (PreviousVersion <> '') and StrToVersion(PreviousVersion, Installed) and StrToVersion(AppVersionText, Current) and
    (ComparePackedVersion(Installed, Current) > 0) and not HasParam('ALLOWDOWNGRADE') then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('Downgrade'), [PreviousVersion, AppVersionText]), mbCriticalError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = RequirementsPage.ID then FillRequirements
  else if CurPageID = ResultPage.ID then FillResult
  else if (CurPageID = wpFinished) and RegistrationFailed then
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('ResultFailed');
    WizardForm.FinishedLabel.Caption := FailureText;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Error: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    Error := ValidateInstallDir(WizardDirValue);
    if Error <> '' then
    begin
      SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
      Result := False;
    end;
  end
  else if CurPageID = RequirementsPage.ID then
  begin
    ClassifyHosts(WizardDirValue);
    DecideHosts;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := RegistrationFailed and (PageID = ExtensionPage.ID);
end;

// Una sola recuperación, siempre sobre la ruta preparada, incluso al cancelar el asistente.
function Recover: String;
var
  FileOk, RegistryOk: Boolean;
begin
  Preparing := False;
  FileOk := RestoreManifest(PreparedDir);
  if not FileOk then Log('No se pudo restaurar o verificar el manifiesto: ' + ManifestFile(PreparedDir));
  RegistryOk := RestoreHosts;
  BackupTaken := False;
  ManifestCreated := False;
  RecoveryFailed := not (FileOk and RegistryOk and CheckHosts);
  if RecoveryFailed then Result := CustomMessage('Partial')
  else Result := CustomMessage('Recovered');
  Log(Result);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  I: Integer;
begin
  Result := CustomMessage('Partial');
  if RecoveryFailed then exit;
  if Preparing then
  begin
    Result := Recover;
    if RecoveryFailed then exit;
  end;
  PreparedDir := WizardDirValue;
  Result := ValidateInstallDir(PreparedDir);
  if Result <> '' then exit;
  ClassifyHosts(PreparedDir);
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].State = HOST_UNKNOWN then
    begin
      Result := CustomMessage('HostChanged');
      exit;
    end;
  DecideHosts;
  Result := ValidateInstallDir(PreparedDir);
  if Result <> '' then exit;
  Result := CustomMessage('HostChanged');
  if not CheckHosts then exit;
  if not RemoveManifestForUpdate(PreparedDir) then
  begin
    Result := CustomMessage('ManifestBlocked');
    if BackupTaken then Result := Result + #13#10 + Recover;
    Log(Result);
    exit;
  end;
  Preparing := True;
  Result := RegisterHosts(PreparedDir);
  if Result = '' then
    if not CloseVoca(PreparedDir, WizardSilent) then Result := CustomMessage('VocaStillRunning');
  if Result <> '' then
  begin
    Log(Result);
    Result := Result + #13#10 + Recover;
  end;
end;

function ReadyToCopy: String;
var
  Pids: TArrayOfString;
begin
  Result := CustomMessage('HostChanged');
  if not Preparing or (WizardDirValue <> PreparedDir) or not CheckHosts or
    not Missing(ManifestFile(PreparedDir)) then exit;
  Result := CustomMessage('VocaStillRunning');
  if not VocaProcessIds(PreparedDir, Pids) or (GetArrayLength(Pids) <> 0) then exit;
  Result := ValidateInstallDir(PreparedDir);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Error: String;
begin
  if CurStep = ssInstall then
  begin
#ifdef TestVariant
    if HasParam('TESTCANCEL') then Abort;
    if HasParam('TESTDRIFT') then Sleep(2000);
    if HasParam('TESTCONCURRENT') then WriteHostValue(Hosts[0].Vendor, 'concurrent');
#endif
    Error := ReadyToCopy;
#ifdef TestFailAfterRegistry
    if Error = '' then Error := 'falla simulada por la prueba';
#endif
    if Error <> '' then
    begin
      if Preparing then Error := Error + #13#10 + Recover;
      Log('Instalación cancelada: ' + Error);
      SuppressibleMsgBox(Error, mbCriticalError, MB_OK, IDOK);
      Abort;
    end;
  end
  else if CurStep = ssPostInstall then
  begin
    Error := WriteManifest(PreparedDir);
    if Error <> '' then
    begin
      RegistrationFailed := True;
      FailureText := FmtMessage(CustomMessage('RegistrationFailed'), [Error]) + #13#10 + Recover;
      Log(FailureText);
      SuppressibleMsgBox(FailureText, mbCriticalError, MB_OK, IDOK);
    end;
    Preparing := False;
  end;
end;

function GetCustomSetupExitCode: Integer;
begin
  if RecoveryFailed then Result := 11
  else if RegistrationFailed then Result := 10
  else Result := 0;
end;

procedure DeinitializeSetup;
var
  MessageText: String;
begin
  if not Preparing then exit;
  MessageText := Recover;
  if RecoveryFailed then SuppressibleMsgBox(MessageText, mbCriticalError, MB_OK, IDOK);
end;

// Resumen con lo que ya se decidió: carpeta, tipo de instalación y qué navegador queda registrado.
function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo,
  MemoGroupInfo, MemoTasksInfo: String): String;
var
  I: Integer;
begin
  Result := MemoDirInfo + NewLine + NewLine;
  if PreviousVersion = '' then Result := Result + FmtMessage(CustomMessage('ReqInstallNew'), [WizardDirValue])
  else if PreviousVersion = AppVersionText then Result := Result + FmtMessage(CustomMessage('ReqInstallRepair'), [PreviousVersion, WizardDirValue])
  else Result := Result + FmtMessage(CustomMessage('ReqInstallUpgrade'), [PreviousVersion, AppVersionText, WizardDirValue]);
  Result := Result + NewLine + NewLine;
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].Replace then Result := Result + FmtMessage(CustomMessage('ReadyHostRegister'), [Hosts[I].Browser]) + NewLine
    else Result := Result + FmtMessage(CustomMessage('ReadyHostKeep'), [Hosts[I].Browser, Hosts[I].OtherExe]) + NewLine;
  Result := Result + NewLine + FmtMessage(CustomMessage('ReqData'), [DataRoot]);
end;

// ---------------------------------------------------------------- desinstalación

procedure DeleteOwnFile(const Path: String);
begin
  if not FileExists(Path) then exit;
  if IsReparsePoint(Path) then
  begin
    UserDataPartial := True;
    Log('Se conserva un enlace: ' + Path);
  end
  else if not DeleteFile(Path) then
  begin
    UserDataPartial := True;
    Log('No se pudo borrar ' + Path);
  end;
end;

function IsHex(const Name: String; Count: Integer): Boolean;
var
  I: Integer;
begin
  Result := False;
  if Length(Name) <> Count then exit;
  for I := 1 to Count do
    if Pos(Name[I], '0123456789abcdefABCDEF') = 0 then exit;
  Result := True;
end;

// PlaybackFrame.ValidId y LyricsStorage.IsEncodedId: validar también el ASCII decodificado.
function VideoId(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if Length(Name) <> 11 then exit;
  for I := 1 to 11 do
    if Pos(Name[I], 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-') = 0 then exit;
  Result := True;
end;

function ManagedName(const FileName: String; Songs: Boolean): Boolean;
var
  Name, Ext, Decoded: String;
  I: Integer;
begin
  Ext := Lowercase(ExtractFileExt(FileName));
  Name := ChangeFileExt(FileName, '');
  Result := (Ext = '.tmp') and IsHex(Name, 32);
  if Result or not Songs then exit;
  if (Ext = '.lrc') and VideoId(Name) then
  begin
    Result := True;
    exit;
  end;
  if ((Ext <> '.lrc') and (Ext <> '.json') and (Ext <> '.offset')) or not IsHex(Name, 22) then exit;
  Decoded := '';
  for I := 0 to 10 do
    Decoded := Decoded + Chr(StrToInt('$' + Copy(Name, 2 * I + 1, 2)));
  Result := VideoId(Decoded);
end;

procedure DeleteOwnFiles(const Folder: String; Songs: Boolean);
var
  Rec: TFindRec;
begin
  if FindFirst(AddBackslash(Folder) + '*', Rec) then
  try
    repeat
      if ((Rec.Attributes and (ATTR_DIRECTORY or ATTR_REPARSE)) = 0) and ManagedName(Rec.Name, Songs) then
        DeleteOwnFile(AddBackslash(Folder) + Rec.Name);
    until not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
end;

procedure DeleteVocaData;
var
  Root, Lyrics, Songs, Custom, Checked: String;
begin
  Root := DataRoot;
  if Missing(Root) then exit;
  UserDataDeleted := True;
  Custom := GetEnv('VOCA_LYRICS_DIRECTORY');
  if IsReparsePoint(Root) or not SafeDirectory(Root, False, Checked) or
    ((Custom <> '') and (not SafeDirectory(Custom, False, Checked) or Overlap(Root, Checked))) then
  begin
    UserDataPartial := True;
    Log('Se conserva la carpeta de datos por redirección o ruta no verificable: ' + Root);
    exit;
  end;
  Lyrics := AddBackslash(Root) + 'Lyrics';
  Songs := AddBackslash(Lyrics) + 'youtube-music';
  if SafeDirectory(Songs, False, Checked) and DirExists(Songs) then
  begin
    DeleteOwnFiles(Songs, True);
    RemoveDir(Songs);
  end;
  if DirExists(Lyrics) and not IsReparsePoint(Lyrics) then RemoveDir(Lyrics);
  DeleteOwnFile(AddBackslash(Root) + 'window.txt');
  DeleteOwnFile(AddBackslash(Root) + 'appearance.json');
  DeleteOwnFile(AddBackslash(Root) + 'privacy.json');
  DeleteOwnFile(AddBackslash(Root) + 'privacy.invalid.json');
  DeleteOwnFile(AddBackslash(Root) + 'account.bin');
  DeleteOwnFile(AddBackslash(Root) + 'account.bin.tmp');
  DeleteOwnFiles(Root, False);
  if not RemoveDir(Root) then
  begin
    UserDataPartial := True;
    Log('La carpeta de datos no quedó vacía; se conserva: ' + Root);
  end;
end;

function InitializeUninstall: Boolean;
var
  Checked: String;
begin
  InitHosts;
  Result := SafeDirectory(ExpandConstant('{app}'), False, Checked);
  if not Result then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('UnsafeDir'), [ExpandConstant('{app}')]), mbError, MB_OK, IDOK);
    exit;
  end;
  Result := CloseVoca(ExpandConstant('{app}'), UninstallSilent);
  if not Result then SuppressibleMsgBox(CustomMessage('VocaStillRunning'), mbError, MB_OK, IDOK);
end;

procedure UnregisterHosts;
var
  I: Integer;
  Value, Dir, Path: String;
  Present, Own: Boolean;
  Raw: AnsiString;
begin
  Dir := ExpandConstant('{app}');
  Path := ManifestFile(Dir);
  Own := OwnManifest(Dir, Raw);
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    if HostSnapshot(Hosts[I].Vendor, Present, Value) then
    begin
      if not Present then continue;
      if (CompareText(Value, Path) = 0) and (Own or Missing(Path)) and RemoveHostValue(Hosts[I].Vendor, Value, True) then
      begin
        Log('Native Messaging eliminado: ' + Hosts[I].Browser);
        continue;
      end;
    end;
    UninstallNotes := UninstallNotes + FmtMessage(CustomMessage('UninstallHostKept'), [Hosts[I].Browser]) + #13#10#13#10;
    Log('Se conserva el registro de ' + Hosts[I].Browser);
  end;
  if Own and SameBytes(Path, Raw) then
    if not DeleteFile(Path) then Log('No se pudo eliminar ' + Path);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Labels: TArrayOfString;
  Notes: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    UnregisterHosts;
    if UninstallSilent then
      DeleteUserData := HasParam('DELETEUSERDATA')
    else if DirExists(DataRoot) then
    begin
      SetArrayLength(Labels, 2);
      Labels[0] := CustomMessage('UninstallKeepData');
      Labels[1] := CustomMessage('UninstallDeleteData');
      // Conservar es el primer botón y la opción predeterminada.
      DeleteUserData := TaskDialogMsgBox(CustomMessage('UninstallDataInstruction'),
        FmtMessage(CustomMessage('UninstallDataText'), [DataRoot]), mbConfirmation, MB_YESNO, Labels, 0) = IDNO;
    end;
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    if DeleteUserData then DeleteVocaData;
    RemoveDir(ExpandConstant('{app}'));
    // El mensaje estándar (UninstalledAll) ya recuerda la extensión y que los datos se conservan. Este aviso
    // aparece antes, solo si hay algo más que contar.
    Notes := '';
    if UserDataDeleted and UserDataPartial then Notes := FmtMessage(CustomMessage('UninstallDataPartial'), [DataRoot])
    else if UserDataDeleted then Notes := FmtMessage(CustomMessage('UninstallDataDeleted'), [DataRoot]);
    if GetEnv('VOCA_LYRICS_DIRECTORY') <> '' then
      Notes := Notes + #13#10#13#10 + FmtMessage(CustomMessage('UninstallCustomData'), [GetEnv('VOCA_LYRICS_DIRECTORY')]);
    if UninstallNotes <> '' then Notes := Notes + #13#10#13#10 + Trim(UninstallNotes);
    if (Trim(Notes) <> '') and not UninstallSilent then MsgBox(Trim(Notes), mbInformation, MB_OK);
  end;
end;
