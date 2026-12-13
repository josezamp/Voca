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
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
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
es.RegistrationFailed=No se pudo registrar Voca en el navegador: %1%n%nSe restauró el registro anterior.
en.RegistrationFailed=Voca could not be registered in the browser: %1%n%nThe previous registration was restored.
es.ResultCaption=Instalación completada
en.ResultCaption=Installation complete
es.ResultDescription=Voca Desktop quedó instalado y registrado.
en.ResultDescription=Voca Desktop is installed and registered.
es.ResultFailed=ATENCIÓN: Voca Desktop se copió, pero no se pudo registrar en el navegador. Se restauró el registro anterior. Volvé a ejecutar este instalador para repararlo.
en.ResultFailed=WARNING: Voca Desktop was copied, but it could not be registered in the browser. The previous registration was restored. Run this installer again to repair it.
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
es.UninstallDataPartial=Se borraron tus datos de Voca en %1, salvo archivos o carpetas que Voca no creó o que son enlaces, que se dejaron intactos.
en.UninstallDataPartial=Your Voca data in %1 was deleted, except files or folders that Voca did not create or that are links, which were left untouched.
es.UninstallCustomData=VOCA_LYRICS_DIRECTORY apunta a %1. Esa carpeta no se tocó.
en.UninstallCustomData=VOCA_LYRICS_DIRECTORY points to %1. That folder was not touched.
es.UninstallHostKept=%1 seguía registrado para otra instalación de Voca. Ese registro se conservó.
en.UninstallHostKept=%1 was registered for another Voca installation. That registration was kept.

[Files]
; appsettings.json es configuración de la instalación y puede contener restricciones administrativas
; (VocaCloud.Enabled, Lrclib.Enabled, Privacy.AutoSearch): si existe, no se reemplaza. Ver installer\README.md.
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Excludes: "appsettings.json"; Flags: ignoreversion recursesubdirs createallsubdirs touch
Source: "{#PayloadDir}\appsettings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist touch
Source: "assets\voca.ico"; DestDir: "{app}"; Flags: ignoreversion touch

[UninstallDelete]
; El manifiesto se genera al instalar (contiene la ruta real), así que Setup no lo tiene en su lista de archivos.
Type: files; Name: "{app}\{#HostName}.json"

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
    HadValue: Boolean; // Había una clave antes de instalar.
    OldValue: String;  // Valor anterior, para restaurarlo si la instalación falla.
    State: Integer;
    OtherExe: String;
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
  ManifestBackup: String;
  BackupTaken, ManifestCreated, InstallSucceeded, RegistrationFailed: Boolean;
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

function NormalizeDir(const Path: String): String;
begin
  Result := Lowercase(AddBackslash(ExpandFileName(Trim(Path))));
end;

function SamePath(const A, B: String): Boolean;
begin
  Result := CompareText(ExpandFileName(Trim(A)), ExpandFileName(Trim(B))) = 0;
end;

// True si Child es Parent o está dentro de él. Compara carpetas completas, no prefijos de texto.
function IsInsideDir(const Child, Parent: String): Boolean;
begin
  Result := Pos(NormalizeDir(Parent), NormalizeDir(Child)) = 1;
end;

function ManifestFile(const Dir: String): String;
begin
  Result := AddBackslash(Dir) + HostName + '.json';
end;

function AttributesOf(const Path: String; var Attr: LongWord): Boolean;
var
  Rec: TFindRec;
begin
  Result := FindFirst(RemoveBackslashUnlessRoot(Path), Rec);
  if Result then
  begin
    Attr := Rec.Attributes;
    FindClose(Rec);
  end;
end;

function IsReparsePoint(const Path: String): Boolean;
var
  Attr: LongWord;
begin
  Result := AttributesOf(Path, Attr) and ((Attr and ATTR_REPARSE) <> 0);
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

function ReadManifestExe(const Manifest: String; var Exe: String): Boolean;
var
  Raw: AnsiString;
begin
  Result := LoadStringFromFile(Manifest, Raw) and JsonReadString(UTF8Decode(Raw), 'path', Exe) and (Exe <> '');
end;

// Chrome lee primero la vista de 32 bits del registro y después la de 64. En HKCU\Software ambas son la
// misma clave, pero se consultan las dos para no depender de esa particularidad.
function ReadHostValue(const Vendor: String; var Value: String): Boolean;
begin
  Result := RegQueryStringValue(HKCU32, HostKey(Vendor), '', Value);
  if not Result then Result := RegQueryStringValue(HKCU64, HostKey(Vendor), '', Value);
end;

function HostValueIs(const Vendor, Expected: String): Boolean;
var
  V32, V64: String;
begin
  Result := RegQueryStringValue(HKCU32, HostKey(Vendor), '', V32) and SamePath(V32, Expected) and
    RegQueryStringValue(HKCU64, HostKey(Vendor), '', V64) and SamePath(V64, Expected);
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
function VocaProcessIds(const Dir: String): TArrayOfString;
var
  Locator, Service, Items, Item: Variant;
  I, Count, Pid: Integer;
  Path: String;
begin
  SetArrayLength(Result, 0);
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery('SELECT ProcessId, ExecutablePath FROM Win32_Process WHERE Name = ''Voca.exe''');
    Count := Items.Count;
    for I := 0 to Count - 1 do
    begin
      Item := Items.ItemIndex(I);
      if not VarIsNull(Item.ExecutablePath) then
      begin
        Path := Item.ExecutablePath;
        if IsInsideDir(ExtractFileDir(Path), Dir) then
        begin
          SetArrayLength(Result, GetArrayLength(Result) + 1);
          Pid := Item.ProcessId;
          Result[GetArrayLength(Result) - 1] := IntToStr(Pid);
        end;
      end;
    end;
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
  Pids := VocaProcessIds(Dir);
  Result := GetArrayLength(Pids) = 0;
  if Result then exit;
  if not Silent then
    if MsgBox(CustomMessage('VocaRunning'), mbConfirmation, MB_YESNO) <> IDYES then exit;
  for I := 0 to GetArrayLength(Pids) - 1 do
  begin
    Log('Cerrando Voca, proceso ' + Pids[I]);
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/PID ' + Pids[I], '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
  Waited := 0;
  repeat
    Sleep(250);
    Waited := Waited + 250;
    Result := GetArrayLength(VocaProcessIds(Dir)) = 0;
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

// Clasifica el registro existente de cada navegador respecto de la carpeta de instalación elegida.
procedure ClassifyHosts(const Dir: String);
var
  I: Integer;
  Value, Exe: String;
begin
  for I := 0 to GetArrayLength(Hosts) - 1 do
  begin
    Hosts[I].OtherExe := '';
    Hosts[I].HadValue := ReadHostValue(Hosts[I].Vendor, Value);
    Hosts[I].OldValue := Value;
    if not Hosts[I].HadValue then
      Hosts[I].State := HOST_NONE
    else if SamePath(Value, ManifestFile(Dir)) then
      Hosts[I].State := HOST_OURS
    else if (Trim(Value) = '') or not FileExists(Value) then
      Hosts[I].State := HOST_ORPHAN
    else if not ReadManifestExe(Value, Exe) or not FileExists(Exe) then
    begin
      Hosts[I].State := HOST_ORPHAN;
      Hosts[I].OtherExe := Exe;
    end
    else if IsInsideDir(ExtractFileDir(Exe), Dir) then
      Hosts[I].State := HOST_OURS
    else
    begin
      Hosts[I].State := HOST_OTHER;
      Hosts[I].OtherExe := Exe;
    end;
    Log(Format('Native Messaging %s: estado %d, valor anterior "%s"', [Hosts[I].Browser, Hosts[I].State, Value]));
  end;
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
    if Hosts[I].State <> HOST_OTHER then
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

procedure DeleteHostKey(const Vendor: String);
begin
  RegDeleteKeyIncludingSubkeys(HKCU64, HostKey(Vendor));
  RegDeleteKeyIncludingSubkeys(HKCU32, HostKey(Vendor));
end;

// Deja cada clave como estaba antes de esta ejecución.
procedure RestoreHosts;
var
  I: Integer;
begin
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].Written then
    begin
      if Hosts[I].HadValue then WriteHostValue(Hosts[I].Vendor, Hosts[I].OldValue)
      else DeleteHostKey(Hosts[I].Vendor);
      Hosts[I].Written := False;
      Log('Native Messaging restaurado: ' + Hosts[I].Browser);
    end;
end;

// Antes de reemplazar archivos se retira el manifiesto: si el navegador intenta abrir Voca mientras se copian,
// no encuentra el host y falla sin ejecutar archivos a medio copiar. Se conserva su contenido para restaurarlo.
procedure RemoveManifestForUpdate(const Dir: String);
var
  Raw: AnsiString;
begin
  if BackupTaken or not FileExists(ManifestFile(Dir)) then exit;
  if not LoadStringFromFile(ManifestFile(Dir), Raw) then exit;
  ManifestBackup := Raw;
  if DeleteFile(ManifestFile(Dir)) then
  begin
    BackupTaken := True;
    Log('Manifiesto retirado durante la actualización.');
  end;
end;

// Deshace lo hecho con el manifiesto en esta ejecución: borra el generado y repone el anterior, si había.
procedure RestoreManifest(const Dir: String);
begin
  if ManifestCreated then
  begin
    DeleteFile(ManifestFile(Dir));
    ManifestCreated := False;
  end;
  if BackupTaken and DirExists(Dir) then
    if SaveStringToFile(ManifestFile(Dir), ManifestBackup, False) then
    begin
      BackupTaken := False;
      Log('Manifiesto anterior restaurado.');
    end;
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

// Antes de copiar archivos: escribe y verifica las claves de los navegadores elegidos. Apuntan al manifiesto,
// que todavía no existe, así que el navegador no puede iniciar Voca hasta que la copia termine. Si algo falla,
// se restauran las claves anteriores y se cancela la instalación antes de tocar ningún archivo.
function RegisterHosts(const Dir: String): String;
var
  I: Integer;
begin
  Result := '';
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if Hosts[I].Replace then
    begin
      Hosts[I].Written := True;
      if not WriteHostValue(Hosts[I].Vendor, ManifestFile(Dir)) then
        Result := 'no se pudo escribir ' + HostKey(Hosts[I].Vendor)
      else if not HostValueIs(Hosts[I].Vendor, ManifestFile(Dir)) then
        Result := 'la clave de ' + Hosts[I].Browser + ' no quedó verificada';
      if Result <> '' then break;
      Log('Native Messaging registrado: ' + Hosts[I].Browser + ' -> ' + ManifestFile(Dir));
    end;
#ifdef TestFailAfterRegistry
  if Result = '' then Result := 'falla simulada por la prueba';
#endif
  if Result <> '' then RestoreHosts;
end;

// Después de copiar archivos: genera el manifiesto con la ruta real de Voca.exe y lo verifica byte a byte.
function WriteManifest(const Dir: String): String;
var
  Exe: String;
  Expected, Raw: AnsiString;
begin
  Result := '';
  Exe := AddBackslash(Dir) + 'Voca.exe';
  // BuildManifest solo produce ASCII (JsonEscape): la conversión a AnsiString no pierde nada y el archivo es
  // UTF-8 válido sin BOM.
  Expected := BuildManifest(Exe);
  if not FileExists(Exe) then Result := 'falta ' + Exe
  else if not SaveStringToFile(ManifestFile(Dir), Expected, False) then Result := 'no se pudo escribir ' + ManifestFile(Dir)
  else
  begin
    ManifestCreated := True;
    if not LoadStringFromFile(ManifestFile(Dir), Raw) or (Raw <> Expected) then
      Result := 'el manifiesto escrito no coincide con el esperado';
  end;
end;

// ---------------------------------------------------------------- validaciones

function InstalledVersion: String;
begin
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', Result) then Result := '';
end;

function ValidateInstallDir(const Dir: String): String;
var
  Data, Custom, Probe, Existing: String;
begin
  Result := '';
  Data := DataRoot;
  if NormalizeDir(Dir) = NormalizeDir(ExtractFileDrive(Dir)) then
  begin
    Result := CustomMessage('DirRoot');
    exit;
  end;
  if IsInsideDir(Dir, Data) then
  begin
    Result := FmtMessage(CustomMessage('DirInsideData'), [Data]);
    exit;
  end;
  if IsInsideDir(Data, Dir) then
  begin
    Result := FmtMessage(CustomMessage('DirContainsData'), [Data, ExpandConstant('{userpf}\Voca')]);
    exit;
  end;
  Custom := GetEnv('VOCA_LYRICS_DIRECTORY');
  if (Custom <> '') and (IsInsideDir(Dir, Custom) or IsInsideDir(Custom, Dir)) then
  begin
    Result := FmtMessage(CustomMessage('DirInsideData'), [Custom]);
    exit;
  end;
  // Permiso de escritura: se prueba en la carpeta existente más cercana, sin crear la de destino.
  Existing := RemoveBackslashUnlessRoot(ExpandFileName(Dir));
  while (Existing <> '') and not DirExists(Existing) and (ExtractFileDir(Existing) <> Existing) do
    Existing := ExtractFileDir(Existing);
  Probe := AddBackslash(Existing) + '.voca-setup-' + GetDateTimeString('yyyymmddhhnnsszzz', #0, #0) + '.tmp';
  if not SaveStringToFile(Probe, '', False) then
    Result := FmtMessage(CustomMessage('DirNotWritable'), [Dir, ExpandConstant('{userpf}\Voca')])
  else
    DeleteFile(Probe);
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
  if RegistrationFailed then Text := AddLine(Text, CustomMessage('ResultFailed'));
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
begin
  Result := True;
  InitHosts;
  PreviousVersion := InstalledVersion;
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
  else if CurPageID = ResultPage.ID then FillResult;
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
    DecideHosts;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  // Se repite todo acá: en modo silencioso las páginas no se muestran, y entre páginas pudo cambiar el equipo.
  Result := ValidateInstallDir(WizardDirValue);
  if Result <> '' then exit;
  ClassifyHosts(WizardDirValue);
  DecideHosts;
  RemoveManifestForUpdate(WizardDirValue);
  if not CloseVoca(WizardDirValue, WizardSilent) then
  begin
    RestoreManifest(WizardDirValue);
    Result := CustomMessage('VocaStillRunning');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Error: String;
begin
  if CurStep = ssInstall then
  begin
    Error := RegisterHosts(WizardDirValue);
    if Error <> '' then
    begin
      RestoreManifest(WizardDirValue);
      Log('Instalación cancelada: ' + Error);
      SuppressibleMsgBox(FmtMessage(CustomMessage('RegistrationFailed'), [Error]), mbCriticalError, MB_OK, IDOK);
      Abort;
    end;
  end
  else if CurStep = ssPostInstall then
  begin
    Error := WriteManifest(ExpandConstant('{app}'));
    if Error <> '' then
    begin
      // Los archivos ya están copiados: se deshace el registro y se informa. Volver a ejecutar el instalador
      // lo repara. GetCustomSetupExitCode devuelve un código distinto de cero.
      RestoreHosts;
      RestoreManifest(ExpandConstant('{app}'));
      RegistrationFailed := True;
      Log('Registro de Native Messaging fallido: ' + Error);
      SuppressibleMsgBox(FmtMessage(CustomMessage('RegistrationFailed'), [Error]), mbCriticalError, MB_OK, IDOK);
    end;
    InstallSucceeded := True;
  end;
end;

function GetCustomSetupExitCode: Integer;
begin
  if RegistrationFailed then Result := 10 else Result := 0;
end;

procedure DeinitializeSetup;
begin
  // Instalación cancelada o fallida después de tocar algo: claves y manifiesto vuelven a su estado anterior.
  if InstallSucceeded then exit;
  RestoreHosts;
  if BackupTaken or ManifestCreated then
  begin
    RestoreManifest(WizardDirValue);
    RemoveDir(WizardDirValue);
  end;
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

// Borra en Folder solo archivos con las extensiones que crea Voca. No entra en subcarpetas ni sigue enlaces.
procedure DeleteOwnFiles(const Folder: String; const Extensions: String);
var
  Rec: TFindRec;
  Ext: String;
begin
  if FindFirst(AddBackslash(Folder) + '*', Rec) then
  try
    repeat
      if (Rec.Name = '.') or (Rec.Name = '..') then continue;
      Ext := Lowercase(ExtractFileExt(Rec.Name));
      if ((Rec.Attributes and (ATTR_DIRECTORY or ATTR_REPARSE)) = 0) and (Ext <> '') and (Pos(Ext + ';', Extensions) > 0) then
        DeleteOwnFile(AddBackslash(Folder) + Rec.Name)
      else
      begin
        UserDataPartial := True;
        Log('Se conserva lo que Voca no creó: ' + AddBackslash(Folder) + Rec.Name);
      end;
    until not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
end;

// Borrado explícito de los datos de Voca: lista cerrada de archivos y carpetas propias, sin seguir enlaces
// simbólicos ni puntos de reanálisis, sin tocar VOCA_LYRICS_DIRECTORY ni archivos que Voca no creó.
procedure DeleteVocaData;
var
  Root, Lyrics, Songs: String;
  Rec: TFindRec;
begin
  Root := DataRoot;
  if not DirExists(Root) then exit;
  if IsReparsePoint(Root) then
  begin
    UserDataPartial := True;
    Log('La carpeta de datos es un enlace; no se borra: ' + Root);
    exit;
  end;
  Lyrics := AddBackslash(Root) + 'Lyrics';
  Songs := AddBackslash(Lyrics) + 'youtube-music';
  if DirExists(Songs) and not IsReparsePoint(Lyrics) and not IsReparsePoint(Songs) then
  begin
    DeleteOwnFiles(Songs, '.lrc;.offset;.json;.tmp;');
    RemoveDir(Songs);
  end;
  if DirExists(Lyrics) and not IsReparsePoint(Lyrics) then RemoveDir(Lyrics);
  DeleteOwnFile(AddBackslash(Root) + 'window.txt');
  DeleteOwnFile(AddBackslash(Root) + 'appearance.json');
  DeleteOwnFile(AddBackslash(Root) + 'privacy.json');
  DeleteOwnFile(AddBackslash(Root) + 'privacy.invalid.json');
  DeleteOwnFile(AddBackslash(Root) + 'account.bin');
  DeleteOwnFile(AddBackslash(Root) + 'account.bin.tmp');
  // Temporales de escritura atómica de Voca: <32 dígitos hexadecimales>.tmp.
  if FindFirst(AddBackslash(Root) + '*.tmp', Rec) then
  try
    repeat
      if (Length(Rec.Name) = 36) and ((Rec.Attributes and (ATTR_DIRECTORY or ATTR_REPARSE)) = 0) then
        DeleteOwnFile(AddBackslash(Root) + Rec.Name);
    until not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
  if not RemoveDir(Root) then
  begin
    UserDataPartial := True;
    Log('La carpeta de datos no quedó vacía; se conserva: ' + Root);
  end;
  UserDataDeleted := True;
end;

function InitializeUninstall: Boolean;
begin
  InitHosts;
  Result := CloseVoca(ExpandConstant('{app}'), UninstallSilent);
  if not Result then SuppressibleMsgBox(CustomMessage('VocaStillRunning'), mbError, MB_OK, IDOK);
end;

procedure UnregisterHosts;
var
  I: Integer;
  Value: String;
begin
  for I := 0 to GetArrayLength(Hosts) - 1 do
    if ReadHostValue(Hosts[I].Vendor, Value) then
    begin
      if SamePath(Value, ManifestFile(ExpandConstant('{app}'))) then
      begin
        DeleteHostKey(Hosts[I].Vendor);
        Log('Native Messaging eliminado: ' + Hosts[I].Browser);
      end
      else
      begin
        UninstallNotes := UninstallNotes + FmtMessage(CustomMessage('UninstallHostKept'), [Hosts[I].Browser]) + #13#10#13#10;
        Log('Native Messaging de otra instalación, se conserva: ' + Hosts[I].Browser + ' -> ' + Value);
      end;
    end;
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
