import test from "node:test";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync, readFileSync, readdirSync, statSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const read = path => readFileSync(join(root, path), "utf8").replace(/^﻿/, "");
const iss = read("installer/Voca.iss");
const build = read("scripts/Empaquetar-Instalador.ps1");
const helpers = read("installer/scripts/VocaInstaller.psm1");
const store = JSON.parse(read("scripts/chrome-web-store.json"));
const version = read("desktop/Voca.Desktop.csproj").match(/<Version>([^<]+)<\/Version>/)[1];
const developmentId = "jpopblnfnakijaigpjeleoibppebpegi";
const code = iss.slice(iss.indexOf("[Code]"));
const setup = section => (iss.match(new RegExp(`^\\[${section}\\]([\\s\\S]*?)(?=^\\[|(?![\\s\\S]))`, "m")) ?? [, ""])[1];

test("instalación por usuario, sin elevación y con AppId estable", () => {
    const options = setup("Setup");
    assert.match(options, /^PrivilegesRequired=lowest$/m);
    assert.doesNotMatch(iss, /PrivilegesRequiredOverridesAllowed/);
    assert.match(options, /^DefaultDirName=\{userpf\}\\\{#InstallFolder\}$/m);
    assert.match(iss, /#define InstallFolder "Voca"/);
    assert.match(options, /^UsePreviousAppDir=yes$/m);
    assert.match(options, /^ArchitecturesAllowed=x64compatible$/m);
    assert.match(options, /^ArchitecturesInstallIn64BitMode=x64compatible$/m);
    // El AppId público no cambia entre versiones: lo fija esta prueba.
    assert.match(iss, /#define AppIdGuid "96BB10F7-DA26-4987-9DE0-F491FF523756"/);
    assert.match(options, /^AppId=\{\{\{#AppIdGuid\}\}$/m);
});

test("no escribe en HKLM, directivas, inicio automático ni accesos directos", () => {
    assert.doesNotMatch(code, /Reg(Write|Delete)\w*\(\s*HKLM/);
    assert.doesNotMatch(code, /Reg(Write|Delete)\w*\(\s*HKEY_LOCAL_MACHINE/);
    assert.equal(setup("Registry").trim(), "");
    assert.equal(setup("Icons").trim(), "");
    assert.doesNotMatch(iss, /CurrentVersion\\Run\b/);
    assert.doesNotMatch(code, /Reg(Write|Delete)\w*\([^)]*Policies/);
    // Las únicas escrituras de registro son las claves de Native Messaging por usuario.
    const writes = code.match(/Reg(Write|Delete)\w*\([^;]*/g);
    assert.ok(writes.every(call => /HKCU(32|64)?, HostKey\(/.test(call)), writes.join("\n"));
    assert.match(code, /RegRoot \+ '\\' \+ Vendor \+ '\\NativeMessagingHosts\\' \+ HostName/);
    assert.match(code, /'Google\\Chrome'/);
    assert.match(code, /'Microsoft\\Edge'/);
    assert.match(iss, /#define RegRoot "Software"/);
});

test("manifiesto nativo con el host, la descripción y el único origen oficial", () => {
    assert.match(iss, /#define HostName "ar\.voca\.desktop"/);
    assert.match(code, /ExtensionOrigin = 'chrome-extension:\/\/\{#ExtensionId\}\/'/);
    assert.match(code, /'  "description": "Voca Desktop",'/);
    assert.match(code, /'  "type": "stdio",'/);
    assert.match(code, /'  "path": "' \+ JsonEscape\(Exe\) \+ '",'/);
    assert.equal((code.match(/allowed_origins/g) ?? []).length, 1);
    assert.match(iss, /#if ExtensionId == "jpopblnfnakijaigpjeleoibppebpegi"\s+#error/);
    for (const file of [iss, build, helpers.replace(/\$script:DevelopmentId = '[a-p]{32}'/, "")])
        assert.ok(!file.replace(/#if ExtensionId == "[a-p]{32}"/, "").includes(developmentId));
});

test("sin red, telemetría, publicidad ni descargas en el instalador", () => {
    assert.doesNotMatch(iss, /DownloadTemporaryFile|CreateDownloadPage|InternetOpen|WinHttp|XMLHTTP|URLDownload|ExtractTemporaryFile/i);
    const urls = [...iss.matchAll(/https?:\/\/[^\s"';]+/g)].map(match => match[0]);
    const allowed = ["https://voca.lacasadelplan.com.ar", "https://dotnet.microsoft.com/download/dotnet/10.0"];
    assert.deepEqual([...new Set(urls)].sort(), allowed.sort());
    // Los enlaces solo se abren con un clic: ShellExec aparece en OpenUrl y en ningún otro lado.
    assert.equal((code.match(/ShellExec\(/g) ?? []).length, 1);
    // Sin ficha pública verificada no hay [Run] que abra la tienda.
    assert.match(iss, /#if StoreUrl != ""\s+\[Run\]/);
});

test("no toca el consentimiento ni los datos salvo pedido explícito", () => {
    // privacy.json solo aparece en el borrado explícito de datos, nunca en una escritura.
    for (const line of code.split("\n").filter(line => line.includes("privacy.")))
        assert.match(line, /DeleteOwnFile\(/, line);
    assert.doesNotMatch(code, /SaveString\w*\([^)]*DataRoot/);
    assert.match(code, /DeleteUserData := HasParam\('DELETEUSERDATA'\)/);
    assert.match(code, /IsReparsePoint\(Root\)/);
    assert.match(iss, /Source: "\{#PayloadDir\}\\appsettings\.json"; DestDir: "\{app\}"; Flags: onlyifdoesntexist/);
    // Conservar es el primer botón (IDYES) del diálogo de desinstalación.
    assert.match(code, /Labels\[0\] := CustomMessage\('UninstallKeepData'\)/);
    assert.match(code, /mbConfirmation, MB_YESNO, Labels, 0\) = IDNO/);
});

test("el borrado valida el ID ASCII de Desktop y el tipo de archivo, incluso para temporales", () => {
    const names = code.slice(code.indexOf("function IsHex"), code.indexOf("procedure DeleteVocaData"));
    assert.ok(read("desktop/Playback.cs").includes("[A-Za-z0-9_-]{11}"));
    assert.match(read("desktop/Privacy.cs"), /PlaybackFrame\.ValidId\(System.Text.Encoding.ASCII.GetString\(Convert.FromHexString\(name\)\)\)/);
    assert.match(names, /Length\(Name\) <> 11/);
    assert.match(names, /IsHex\(Name, 22\)[\s\S]*Chr\(StrToInt[\s\S]*VideoId\(Decoded\)/);
    assert.match(names, /\(Ext = '\.lrc'\) and VideoId\(Name\)/);
    assert.match(names, /\(Ext = '\.tmp'\) and IsHex\(Name, 32\)/);
    assert.match(names, /ATTR_DIRECTORY or ATTR_REPARSE[\s\S]*ManagedName\(Rec.Name, Songs\)/);
    assert.doesNotMatch(code, /Length\(Rec.Name\) = 36|Pos\(Ext \+|DelTree\(/);
    assert.match(code, /SafeDirectory\(Custom, False, Checked\) or Overlap\(Root, Checked\)/);
});

test("las rutas se resuelven con Windows y se vuelven a verificar antes de la copia", () => {
    assert.match(code, /GetFinalPathNameByHandleW@kernel32/);
    assert.match(code, /Attr := WinAttributes\(Part\)[\s\S]*ATTR_DIRECTORY or ATTR_REPARSE/);
    assert.match(code, /SafeDirectory\(Location, False, Custom\)[\s\S]*Overlap\(Target, Custom\)/);
    assert.match(code, /function PrepareToInstall[\s\S]*ValidateInstallDir\(PreparedDir\)[\s\S]*function ReadyToCopy[\s\S]*ValidateInstallDir\(PreparedDir\)/);
    assert.match(code, /if CurStep = ssInstall then[\s\S]*Error := ReadyToCopy;[\s\S]*Abort;/);
    assert.match(code, /Before\.OldValue <> Hosts\[I\]\.OldValue[\s\S]*Decided := False/);
    assert.doesNotMatch(code, /SaveStringToFile\(Probe/);
});

test("el manifiesto queda fuera de servicio antes del cierre y la recuperación se verifica", () => {
    assert.match(setup("Setup"), /^CloseApplications=no$/m);
    assert.match(code, /if not RemoveManifestForUpdate\(PreparedDir\) then[\s\S]*?exit;[\s\S]*?RegisterHosts\(PreparedDir\)[\s\S]*?CloseVoca\(PreparedDir/);
    assert.match(code, /if not DeleteFile\(Path\) then exit;\s*BackupTaken := True;\s*Result := Missing\(Path\)/);
    assert.match(code, /PublishManifest\(Dir, ManifestBackup\) and SameBytes\(Path, ManifestBackup\)/);
    assert.match(code, /if not Ok and Hosts\[I\]\.Written and HostValueIs/);
    assert.match(code, /RecoveryFailed := not \(FileOk and RegistryOk and CheckHosts\)/);
    assert.match(code, /if RecoveryFailed then Result := 11/);
    assert.doesNotMatch(code, /RegDeleteKeyIncludingSubkeys/);
    assert.equal(setup("UninstallDelete").trim(), "");
    assert.equal(store.itemId, "hjgmcgedhgcahdnnefepliobgclidfif");
    const production = code.replace(/#ifdef Test(?:Variant|FailAfterRegistry)[\s\S]*?#endif/g, "");
    assert.doesNotMatch(production, /HasParam\('TEST|falla simulada/);
});

test("la versión sale de una sola fuente y el empaquetado no descarga herramientas", () => {
    for (const [name, text] of [["Voca.iss", iss], ["Empaquetar-Instalador.ps1", build], ["VocaInstaller.psm1", helpers]])
        assert.ok(!text.includes(version), `${name} repite la versión ${version}`);
    for (const text of [build, helpers])
        assert.doesNotMatch(text, /Invoke-WebRequest|Invoke-RestMethod|Start-BitsTransfer|\bwinget\b|\bchoco\b|Install-Module|Install-Package|\biwr\b|\birm\b/i);
    assert.match(build, /-p:PublishTrimmed=false/);
    // Fechas fijas dentro del instalador: el mismo commit produce el mismo SHA-256.
    assert.match(iss, /^TouchDate=\{#BuildDate\}$/m);
    for (const entry of setup("Files").split("\n").filter(line => line.startsWith("Source:")))
        assert.match(entry, /Flags: [^;]*\btouch\b/, entry);
    assert.match(build, /Get-VocaVersion/);
    assert.match(helpers, /desktop\\Voca\.Desktop\.csproj/);
});

test("ambos idiomas tienen todos los mensajes propios", () => {
    const messages = [...iss.matchAll(/^(es|en)\.(\w+)=/gm)].map(match => `${match[1]}.${match[2]}`);
    const names = new Set(messages.map(name => name.slice(3)));
    for (const name of names) {
        assert.ok(messages.includes(`es.${name}`), `falta es.${name}`);
        assert.ok(messages.includes(`en.${name}`), `falta en.${name}`);
    }
    for (const used of code.matchAll(/CustomMessage\('(\w+)'\)/g))
        assert.ok(names.has(used[1]), `mensaje sin definir: ${used[1]}`);
});

test("el ID de tienda del módulo coincide con su clave y difiere del de desarrollo", {
    skip: process.platform !== "win32"
}, () => {
    const output = execFileSync("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command",
        `Import-Module '${join(root, "installer", "scripts", "VocaInstaller.psm1")}' -Force; ` +
        "$i = Get-StoreIdentity; [pscustomobject]@{ id = $i.ItemId; dev = $i.DevelopmentId; version = Get-VocaVersion; " +
        "publisher = Get-VocaPublisher; url = Get-StoreUrl $i.ItemId } | ConvertTo-Json"], { encoding: "utf8" });
    const result = JSON.parse(output);
    assert.equal(result.id, store.itemId);
    assert.equal(result.dev, developmentId);
    assert.equal(result.version, version);
    assert.ok(result.publisher.length > 3);
    const distribution = read("web/src/config/distribution.ts");
    if (/chromeWebStore:\s*\{\s*url:\s*null/.test(distribution)) assert.equal(result.url, "");
});

const output = join(root, "artifacts", "installer");
const installer = join(output, `Voca-Setup-${version}-x64.exe`);
test("artefactos: SHA-256, información de compilación y contenido", {
    skip: !existsSync(installer) && "ejecutá scripts\\Empaquetar-Instalador.ps1 para generar el instalador"
}, () => {
    const bytes = readFileSync(installer);
    const hash = createHash("sha256").update(bytes).digest("hex");
    assert.equal(readFileSync(join(output, "SHA256SUMS.txt"), "utf8"), `${hash}  Voca-Setup-${version}-x64.exe\n`);
    const info = JSON.parse(readFileSync(join(output, `Voca-Setup-${version}-x64.json`), "utf8"));
    assert.equal(info.version, version);
    assert.equal(info.sha256, hash);
    assert.equal(info.size, bytes.length);
    assert.equal(info.testVariant, false);
    assert.equal(info.runtime.mode, "self-contained");
    assert.match(info.runtime.windowsDesktop, /^10\./);
    assert.equal(info.extension.itemId, store.itemId);
    assert.equal(info.extension.allowedOrigin, `chrome-extension://${store.itemId}/`);
    assert.equal(bytes.subarray(0, 2).toString("latin1"), "MZ");
    const names = info.payload.list.map(file => file.Path.toLowerCase());
    for (const required of ["voca.exe", "voca.dll", "appsettings.json", "voca.runtimeconfig.json"])
        assert.ok(names.includes(required), required);
    for (const name of names)
        assert.doesNotMatch(name, /\.(pdb|pfx|p12|pem|key|snk|lrc|offset|log)$|^ar\.voca\.desktop|account\.bin|privacy\.json|window\.txt|appearance\.json/);
    // La publicación que entró al instalador sigue siendo la misma que se listó.
    const payload = join(output, "payload", "self-contained");
    if (existsSync(payload)) {
        for (const file of info.payload.list.filter(file => /^(voca\.|appsettings)/i.test(file.Path))) {
            const data = readFileSync(join(payload, file.Path));
            assert.equal(createHash("sha256").update(data).digest("hex"), file.Sha256, file.Path);
            assert.ok(!data.includes(developmentId), file.Path);
            assert.ok(!data.includes("PRIVATE KEY"), file.Path);
        }
        assert.equal(readFileSync(join(payload, "appsettings.json"), "utf8"), read("desktop/appsettings.json"));
        const total = readdirSync(payload, { recursive: true }).filter(name => statSync(join(payload, name)).isFile()).length;
        assert.equal(total, info.payload.files);
    }
});
