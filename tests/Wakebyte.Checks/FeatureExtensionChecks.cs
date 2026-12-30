using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Renci.SshNet.Common;
using Wakebyte;
using Wakebyte.Localization;
using Wakebyte.Services;

internal static class FeatureExtensionChecks
{
    private sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    private static Computer ValidDevice(string name, string host, string mac, string fallback = "", string system = "Debian") => new()
    {
        Name = name,
        Host = host,
        FallbackHost = fallback,
        Mac = mac,
        System = system,
        Broadcast = "192.168.1.255",
        SshEnabled = true
    };

    public static async Task RunAsync(Func<string, Func<Task>, Task> check, Action<bool, string> assert, string root, int fixturePort)
    {
        var localizer = Localizer.Current;
        await check("New configuration fields default and legacy files load", async () =>
        {
            var fresh = new Computer();
            assert(fresh.FallbackHost == "" && fresh.RelayHostId is null && fresh.RelayCommand == DeviceValidation.DefaultRelayCommand, "new field defaults");
            var directory = Path.Combine(root, "legacy-config"); Directory.CreateDirectory(directory);
            var id = Guid.NewGuid();
            var legacy = $$"""[{"Id":"{{id}}","Name":"Legacy","Host":"192.168.1.10","Mac":"AA:BB:CC:DD:EE:FE","System":"Windows","SshPort":22,"WolPort":9,"Broadcast":"192.168.1.255","SshHost":"","SshEnabled":true,"User":"","RememberUser":false,"RememberSecret":false,"Auth":"Hasło","KeyPath":"","IconId":"desktop","Elevation":"sudo-n","TimeoutSeconds":12,"UseCustomCommands":false,"PowerOffCommand":"","RebootCommand":"","CustomSudoPassword":false}]""";
            await File.WriteAllTextAsync(Path.Combine(directory, "computers.json"), legacy);
            var store = new DataStore(directory);
            var loaded = await store.ReadAsync("computers.json", () => new List<Computer>(), DeviceValidation.ValidateList);
            assert(loaded.Count == 1 && loaded[0].Id == id && loaded[0].FallbackHost == "" && loaded[0].RelayHostId is null && loaded[0].RelayCommand == DeviceValidation.DefaultRelayCommand, "legacy defaults");
        });
        await check("Fallback address validation rejects duplicates and malformed hosts", () =>
        {
            var c = ValidDevice("Fallback", "192.168.1.10", "AA:BB:CC:DD:EE:FE", "100.64.0.5");
            DeviceValidation.Validate(c);
            c.FallbackHost = "192.168.1.10";
            try { DeviceValidation.Validate(c); throw new Exception("duplicate fallback accepted"); } catch (ArgumentException e) { assert(e.Message == L.T("adres_zapasowy_musi_byc_inny_niz_adres_glowny"), "duplicate fallback message"); }
            c.FallbackHost = "bad host";
            try { DeviceValidation.Validate(c); throw new Exception("invalid fallback accepted"); } catch (ArgumentException) { }
            c.FallbackHost = "100.64.0.5:22";
            try { DeviceValidation.Validate(c); throw new Exception("host with port accepted"); } catch (ArgumentException) { }
            return Task.CompletedTask;
        });
        await check("Relay validation rejects self, missing, disabled, cycles and bad templates", () =>
        {
            var relay = ValidDevice("Relay", "192.168.1.20", "AA:BB:CC:DD:EE:FD");
            var target = ValidDevice("Target", "192.168.1.21", "AA:BB:CC:DD:EE:FE");
            target.RelayHostId = target.Id;
            try { DeviceValidation.Validate(target); throw new Exception("self relay accepted"); } catch (ArgumentException e) { assert(e.Message == L.T("serwer_posredni_nie_moze_byc_tym_samym_urzadzeniem"), "self relay message"); }
            target.RelayHostId = relay.Id;
            DeviceValidation.ValidateList([relay, target]);
            DeviceValidation.ValidateRelayCommand(DeviceValidation.DefaultRelayCommand);
            DeviceValidation.ValidateRelayCommand("custom {mac} -> {broadcast}:{port}");
            DeviceValidation.ValidateRelayCommand("custom {mac} {ip} {broadcast} {port}");
            foreach (var template in new[] { "", "  ", "wakeonlan {broadcast}", "wakeonlan {mac} {foo}", "wakeonlan {mac}\necho x", "wakeonlan {mac} " + new string('x', 1100) })
            {
                try { DeviceValidation.ValidateRelayCommand(template); throw new Exception("invalid template accepted"); } catch (ArgumentException) { }
            }
            try { DeviceValidation.ValidateList([target]); throw new Exception("missing relay accepted"); } catch (ArgumentException) { }
            relay.SshEnabled = false;
            try { DeviceValidation.ValidateList([relay, target]); throw new Exception("disabled relay accepted"); } catch (ArgumentException e) { assert(e.Message == L.T("serwer_posredni_musi_miec_wlaczone_ssh"), "disabled relay message"); }
            relay.SshEnabled = true;
            relay.RelayHostId = target.Id;
            try { DeviceValidation.ValidateList([relay, target]); throw new Exception("relay cycle accepted"); } catch (ArgumentException e) { assert(e.Message == L.T("petla_serwerow_posrednich"), "cycle message"); }
            return Task.CompletedTask;
        });
        await check("Configuration export omits secrets/runtime fields and roundtrips", async () =>
        {
            var directory = Path.Combine(root, "transfer-roundtrip");
            var relay = ValidDevice("Relay", "192.168.1.30", "AA:BB:CC:DD:EE:10");
            relay.RememberUser = true; relay.User = "fixture-user";
            var target = ValidDevice("Target", "192.168.1.31", "AA:BB:CC:DD:EE:11", "100.64.0.5");
            target.Auth = "Klucz SSH"; target.KeyPath = "C:/keys/id_ed25519"; target.RememberUser = true; target.User = "admin";
            target.RememberSecret = true; target.RelayHostId = relay.Id; target.RelayCommand = "wakeonlan -i {broadcast} -p {port} {mac}";
            target.Availability = Reachability.Available; target.IsBusy = true; target.Operation = "secret-runtime"; target.ResolvedHost = "10.0.0.1"; target.ResolvedSshHost = "10.0.0.1"; target.ActiveRoute = AddressRoute.Lan; target.SshAvailable = true;
            target.UseCustomCommands = true; target.PowerOffCommand = "sudo poweroff"; target.RebootCommand = "sudo reboot";
            var service = new DeviceTransferService();
            var path = Path.Combine(directory, "devices.json");
            await service.ExportAsync(path, [relay, target], CancellationToken.None);
            var text = await File.ReadAllTextAsync(path);
            using (var doc = JsonDocument.Parse(text))
            {
                var rootElement = doc.RootElement;
                assert(rootElement.GetProperty("format").GetString() == DeviceTransferService.FormatName && rootElement.GetProperty("version").GetInt32() == 1 && rootElement.GetProperty("exportedAt").GetDateTimeOffset() != default, "export header");
                var devices = rootElement.GetProperty("devices");
                assert(devices.GetArrayLength() == 2, "export device count");
                var exported = devices.EnumerateArray().Single(x => x.GetProperty("Name").GetString() == "Target");
                assert(!exported.GetProperty("RememberSecret").GetBoolean(), "exported rememberSecret not cleared");
                assert(exported.GetProperty("FallbackHost").GetString() == "100.64.0.5" && exported.GetProperty("RelayHostId").GetGuid() == relay.Id, "new fields missing from export");
                assert(exported.GetProperty("KeyPath").GetString() == "C:/keys/id_ed25519" && exported.GetProperty("UseCustomCommands").GetBoolean(), "config fields missing from export");
            }
            assert(!text.Contains("secret-runtime") && !text.Contains("\"Availability\"") && !text.Contains("\"IsBusy\"") && !text.Contains("\"Operation\"") && !text.Contains("\"ResolvedHost\"") && !text.Contains("\"ActiveRoute\"") && !text.Contains("\"SshAvailable\""), "runtime fields exported");
            assert(!text.Contains("\"Secret\"") && !text.Contains("\"Password\"", StringComparison.OrdinalIgnoreCase), "secret fields exported");
            assert(Directory.GetFiles(directory, "*.tmp-*").Length == 0, "temporary export left behind");
            var loaded = await service.ReadDocumentAsync(path, CancellationToken.None);
            var loadedTarget = loaded.Devices.Single(x => x.Id == target.Id);
            assert(loaded.Devices.Count == 2 && !loadedTarget.RememberSecret && loadedTarget.FallbackHost == "100.64.0.5" && loadedTarget.RelayHostId == relay.Id && loadedTarget.RelayCommand == target.RelayCommand && loadedTarget.KeyPath == target.KeyPath && loadedTarget.User == "admin", "roundtrip fields");
            assert((await service.ImportAsync(path, CancellationToken.None)).Devices.Count == 2, "import alias");
            await service.ExportAsync(path, [relay], CancellationToken.None);
            assert((await service.ReadDocumentAsync(path, CancellationToken.None)).Devices.Count == 1, "overwrite export");
        });
        await check("Import rejects malformed files, limits, duplicate IDs and invalid devices", async () =>
        {
            var directory = Path.Combine(root, "transfer-ifps"); Directory.CreateDirectory(directory);
            var service = new DeviceTransferService();
            async Task ExpectInvalid(string name, string content, bool tooLarge = false)
            {
                var file = Path.Combine(directory, name);
                if (tooLarge) { using var fs = new FileStream(file, FileMode.Create, FileAccess.Write); fs.SetLength(DeviceTransferService.MaxFileBytes + 1); }
                else await File.WriteAllTextAsync(file, content);
                try { await service.ReadDocumentAsync(file, CancellationToken.None); throw new Exception("invalid import accepted: " + name); }
                catch (InvalidDataException) { }
            }
            try { await service.ReadDocumentAsync(Path.Combine(directory, "missing.json"), CancellationToken.None); throw new Exception("missing file accepted"); } catch (FileNotFoundException) { }
            await ExpectInvalid("broken.json", "not json");
            await ExpectInvalid("format.json", """{"format":"other","version":1,"devices":[]}""");
            await ExpectInvalid("version.json", """{"format":"wakebyte.devices","version":2,"devices":[]}""");
            await ExpectInvalid("null-devices.json", """{"format":"wakebyte.devices","version":1,"devices":null}""");
            await ExpectInvalid("large.json", "", tooLarge: true);
            var duplicate = ValidDevice("One", "192.168.1.40", "AA:BB:CC:DD:EE:20");
            var duplicateTwo = ValidDevice("Two", "192.168.1.41", "AA:BB:CC:DD:EE:21"); duplicateTwo.Id = duplicate.Id;
            await ExpectInvalid("duplicate-id.json", JsonSerializer.Serialize(new TransferDocument { Format = DeviceTransferService.FormatName, Version = 1, Devices = [duplicate, duplicateTwo] }));
            var invalid = ValidDevice("Bad", "192.168.1.42", "AA:BB:CC:DD:EE:22"); invalid.Mac = "FF:FF:FF:FF:FF:FF";
            await ExpectInvalid("invalid-device.json", JsonSerializer.Serialize(new TransferDocument { Format = DeviceTransferService.FormatName, Version = 1, Devices = [invalid] }));
            var many = Enumerable.Range(0, DeviceTransferService.MaxDevices + 1).Select(i => ValidDevice("Many " + i, $"192.168.1.43", "AA:BB:CC:DD:EE:23")).ToList();
            var payload = JsonSerializer.SerializeToUtf8Bytes(new TransferDocument { Format = DeviceTransferService.FormatName, Version = 1, Devices = many });
            assert(payload.Length < DeviceTransferService.MaxFileBytes, "max device test file too large");
            await ExpectInvalid("too-many.json", System.Text.Encoding.UTF8.GetString(payload));
            var sentinelDirectory = Path.Combine(root, "transfer-sentinel"); Directory.CreateDirectory(sentinelDirectory);
            var sentinelPath = Path.Combine(sentinelDirectory, "computers.json"); await File.WriteAllTextAsync(sentinelPath, "original-config");
            try { await service.ReadDocumentAsync(Path.Combine(directory, "broken.json"), CancellationToken.None); } catch (InvalidDataException) { }
            assert(await File.ReadAllTextAsync(sentinelPath) == "original-config", "failed import changed config");
            var exportDirectory = Path.Combine(root, "transfer-atomic-target"); Directory.CreateDirectory(exportDirectory);
            try { await service.ExportAsync(exportDirectory, [ValidDevice("Valid", "192.168.1.44", "AA:BB:CC:DD:EE:24")], CancellationToken.None); throw new Exception("export to directory accepted"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            assert(Directory.GetFiles(Path.GetDirectoryName(exportDirectory)!, Path.GetFileName(exportDirectory) + ".tmp-*").Length == 0, "failed export left temporary file");
        });
        await check("Import merge updates by ID, skips duplicates, preserves secrets and clears missing relays", () =>
        {
            var existingRelay = ValidDevice("Relay", "192.168.1.50", "AA:BB:CC:DD:EE:30");
            var existingA = ValidDevice("Old A", "192.168.1.51", "AA:BB:CC:DD:EE:31"); existingA.RememberSecret = true;
            var existingB = ValidDevice("Existing B", "192.168.1.52", "AA:BB:CC:DD:EE:32");
            var existing = new List<Computer> { existingRelay, existingA, existingB };
            var updatedA = ValidDevice("Updated A", "192.168.1.53", "AA:BB:CC:DD:EE:31", "100.64.0.10"); updatedA.Id = existingA.Id; updatedA.RememberSecret = true;
            var newC = ValidDevice("New C", "192.168.1.54", "AA:BB:CC:DD:EE:33"); newC.RelayHostId = Guid.NewGuid();
            var duplicateMac = ValidDevice("Dup MAC", "192.168.1.55", "AA:BB:CC:DD:EE:32");
            var duplicateHost = ValidDevice("Dup Host", "192.168.1.52", "AA:BB:CC:DD:EE:34");
            var newF = ValidDevice("New F", "192.168.1.56", "AA:BB:CC:DD:EE:35"); newF.RelayHostId = existingRelay.Id;
            var document = new TransferDocument { Format = DeviceTransferService.FormatName, Version = 1, Devices = [updatedA, newC, duplicateMac, duplicateHost, newF] };
            var service = new DeviceTransferService();
            var result = service.Merge(existing, document);
            assert(result.Added == 2 && result.Updated == 1 && result.SkippedDuplicates == 2 && result.ClearedRelayReferences == 1, $"merge counts {result.Added}/{result.Updated}/{result.SkippedDuplicates}/{result.ClearedRelayReferences}");
            assert(result.Notes.Count == 3 && result.Notes.Any(x => x.Contains("New C")) && result.Notes.Any(x => x.Contains("Dup MAC")) && result.Notes.Any(x => x.Contains("Dup Host")), "merge notes");
            var mergedA = result.Devices.Single(x => x.Id == existingA.Id);
            assert(mergedA.Name == "Updated A" && mergedA.FallbackHost == "100.64.0.10" && mergedA.RememberSecret, "update or local secret preservation");
            assert(result.Devices.Single(x => x.Id == newC.Id).RelayHostId is null, "missing relay not cleared");
            assert(result.Devices.Single(x => x.Id == newF.Id).RelayHostId == existingRelay.Id, "valid relay removed");
            assert(existingA.Name == "Old A" && existingA.FallbackHost == "", "merge mutated existing objects");
            DeviceValidation.ValidateList(result.Devices);
            var x = ValidDevice("Cycle X", "192.168.1.57", "AA:BB:CC:DD:EE:36");
            var y = ValidDevice("Cycle Y", "192.168.1.58", "AA:BB:CC:DD:EE:37");
            x.RelayHostId = y.Id; y.RelayHostId = x.Id;
            try { service.Merge(existing, new TransferDocument { Format = DeviceTransferService.FormatName, Version = 1, Devices = [x, y] }); throw new Exception("import cycle accepted"); }
            catch (InvalidDataException) { }
            assert(existing.Count == 3 && existingA.Name == "Old A", "cycle import mutated existing");
            return Task.CompletedTask;
        });
        await check("Dual-address probe reports LAN priority, fallback and closed states", async () =>
        {
            var probe = new NetworkProbe();
            var primary = ValidDevice("Probe LAN", "127.0.0.1", "AA:BB:CC:DD:EE:40", "127.0.0.2"); primary.SshPort = fixturePort;
            var lanResult = await probe.CheckAsync(primary, CancellationToken.None);
            assert(lanResult.HostResponded && lanResult.HostAddress == "127.0.0.1" && lanResult.SshResponded == true && lanResult.SshAddress == "127.0.0.1", "LAN priority failed");
            var fallback = ValidDevice("Probe fallback", "192.0.2.1", "AA:BB:CC:DD:EE:41", "127.0.0.1"); fallback.SshPort = fixturePort;
            var fallbackResult = await probe.CheckAsync(fallback, CancellationToken.None);
            assert(fallbackResult.HostResponded && fallbackResult.HostAddress == "127.0.0.1" && fallbackResult.SshResponded == true && fallbackResult.SshAddress == "127.0.0.1", $"fallback probe failed: {fallbackResult}");
            var primaryOnly = ValidDevice("Probe primary", "127.0.0.1", "AA:BB:CC:DD:EE:42", "192.0.2.1"); primaryOnly.SshPort = fixturePort;
            var primaryResult = await probe.CheckAsync(primaryOnly, CancellationToken.None);
            assert(primaryResult.HostAddress == "127.0.0.1" && primaryResult.SshAddress == "127.0.0.1" && primaryResult.HostResponded && primaryResult.SshResponded == true, "primary with unreachable fallback");
            var closed = ValidDevice("Probe closed", "192.0.2.1", "AA:BB:CC:DD:EE:43", "192.0.2.2"); closed.SshPort = fixturePort;
            var closedResult = await probe.CheckAsync(closed, CancellationToken.None);
            assert(!closedResult.HostResponded && closedResult.SshResponded == false && closedResult.HostAddress is null && closedResult.SshAddress is null, "closed probe result");
            var separateSsh = ValidDevice("Probe SSH host", "192.0.2.1", "AA:BB:CC:DD:EE:44"); separateSsh.SshHost = "127.0.0.1"; separateSsh.SshPort = fixturePort;
            var separateResult = await probe.CheckAsync(separateSsh, CancellationToken.None);
            assert(!separateResult.HostResponded && separateResult.SshResponded == true && separateResult.SshAddress == "127.0.0.1", "separate SSH host counted as host response");
            var sshOff = ValidDevice("Probe no SSH", "127.0.0.1", "AA:BB:CC:DD:EE:45"); sshOff.SshEnabled = false;
            var offResult = await probe.CheckAsync(sshOff, CancellationToken.None);
            assert(offResult.HostResponded && offResult.SshResponded is null && offResult.SshAddress is null, "disabled SSH probe");
        });
        await check("SSH fallback trusts fallback endpoint and skips fallback on auth errors", async () =>
        {
            var directory = Path.Combine(root, "ssh-fallback"); var hosts = new KnownHosts(new DataStore(directory)); await hosts.LoadAsync();
            var service = new SshService(hosts);
            var device = ValidDevice("SSH fallback", "127.0.0.2", "AA:BB:CC:DD:EE:50", "127.0.0.1"); device.SshPort = fixturePort; device.TimeoutSeconds = 3;
            var credentials = new LoginCredentials("fixture-user", "fixture-password", false, false);
            HostIdentity? fallbackIdentity = null;
            try { await service.ExecuteAsync(device, credentials, RemoteAction.Test, CancellationToken.None); throw new Exception("unknown fallback key accepted"); }
            catch (HostKeyApprovalRequiredException e)
            {
                fallbackIdentity = e.Presented;
                assert(e.Previous is null && e.Presented.Endpoint == $"[127.0.0.1]:{fixturePort}", $"wrong approval endpoint: {e.Presented.Endpoint}");
            }
            assert(fallbackIdentity is not null && hosts.Get(KnownHosts.Endpoint(device)) is null, "primary endpoint unexpectedly trusted");
            await hosts.TrustAsync(fallbackIdentity!);
            var result = await service.ExecuteAsync(device, credentials, RemoteAction.Test, CancellationToken.None);
            assert(result.Confirmed && result.UsedHost == "127.0.0.1", $"fallback result used {result.UsedHost}");
            assert(hosts.Get(KnownHosts.Endpoint(device)) is null && hosts.Get(KnownHosts.Endpoint(device, "127.0.0.1")) is not null, "fallback endpoint identity persistence");
            assert(KnownHosts.Endpoint(device) == $"[127.0.0.2]:{fixturePort}" && KnownHosts.Endpoint(device, "127.0.0.1") == $"[127.0.0.1]:{fixturePort}", "endpoint builder");
            var overrideHost = new Computer { Host = "192.168.1.60", SshHost = "192.168.1.61", FallbackHost = "100.64.0.60", SshPort = 2222 };
            assert(KnownHosts.Endpoint(overrideHost) == "[192.168.1.61]:2222" && KnownHosts.Endpoint(overrideHost, "100.64.0.60") == "[100.64.0.60]:2222", "SshHost endpoint builder");
            var withoutFallback = ValidDevice("Vault context", "192.168.1.60", "AA:BB:CC:DD:EE:51");
            var withFallback = ValidDevice("Vault context", "192.168.1.60", "AA:BB:CC:DD:EE:51", "100.64.0.60");
            assert(CredentialVault.Context(withoutFallback) == CredentialVault.Context(withFallback), "vault context changed with fallback");

            var authHosts = new KnownHosts(new DataStore(Path.Combine(root, "ssh-auth-no-fallback"))); await authHosts.LoadAsync();
            var authService = new SshService(authHosts);
            var authDevice = ValidDevice("SSH auth", "127.0.0.1", "AA:BB:CC:DD:EE:52", "127.0.0.2"); authDevice.SshPort = fixturePort; authDevice.TimeoutSeconds = 3;
            try { await authService.ExecuteAsync(authDevice, credentials, RemoteAction.Test, CancellationToken.None); throw new Exception("unknown primary key accepted"); }
            catch (HostKeyApprovalRequiredException e) { assert(e.Presented.Endpoint == $"[127.0.0.1]:{fixturePort}", "primary approval endpoint"); await authHosts.TrustAsync(e.Presented); }
            try { await authService.ExecuteAsync(authDevice, credentials with { Secret = "wrong-password" }, RemoteAction.Test, CancellationToken.None); throw new Exception("auth error was hidden by fallback"); }
            catch (SshAuthenticationException) { }
            var authOk = await authService.ExecuteAsync(authDevice, credentials, RemoteAction.Test, CancellationToken.None);
            assert(authOk.Confirmed && authOk.UsedHost == "127.0.0.1", "primary auth retry failed");
        });
        await check("Relay command expansion and automatic WOL route resolution", () =>
        {
            var target = ValidDevice("Target", "100.64.0.5", "AA:BB:CC:DD:EE:FE");
            target.Broadcast = "192.168.1.255"; target.WolPort = 9;
            assert(RelayCommandResolver.Resolve(target) == "wakeonlan -i 192.168.1.255 -p 9 AA:BB:CC:DD:EE:FE", "default relay command");
            target.Broadcast = "attacker; reboot"; target.WolPort = 0; target.Mac = "aa-bb-cc-dd-ee-fe";
            assert(RelayCommandResolver.Resolve(target, "custom {mac} {broadcast} {port}") == "custom AA:BB:CC:DD:EE:FE 255.255.255.255 9", "relay defaults or normalization");
            assert(RelayCommandResolver.Resolve(target, "wakeonlan -i {ip} -p {port} {mac}") == "wakeonlan -i 100.64.0.5 -p 9 AA:BB:CC:DD:EE:FE", "ip placeholder");
            var targetNoMac = ValidDevice("No MAC", "100.64.0.5", "AA:BB:CC:DD:EE:FE"); targetNoMac.Mac = "";
            try { RelayCommandResolver.Resolve(targetNoMac); throw new Exception("missing MAC resolved"); } catch (ArgumentException) { }
            try { RelayCommandResolver.Resolve(target, "wakeonlan {broadcast}") ; throw new Exception("template without MAC accepted"); } catch (ArgumentException) { }
            try { RelayCommandResolver.Resolve(target, "wakeonlan {mac} {evil}"); throw new Exception("unknown placeholder accepted"); } catch (ArgumentException) { }

            var subnet = LocalNetworks.Build("Ethernet", IPAddress.Parse("192.168.1.10"), IPAddress.Parse("255.255.255.0"), true)!;
            var relayId = Guid.NewGuid();
            var local = ValidDevice("Local", "192.168.1.20", "AA:BB:CC:DD:EE:60"); local.Broadcast = "192.168.1.255"; local.RelayHostId = relayId;
            var localDefaultBroadcast = ValidDevice("Local default", "192.168.1.21", "AA:BB:CC:DD:EE:61"); localDefaultBroadcast.RelayHostId = relayId;
            var tailscale = ValidDevice("Tailscale", "100.64.0.5", "AA:BB:CC:DD:EE:62"); tailscale.RelayHostId = relayId;
            var hostname = ValidDevice("Hostname", "pc.local", "AA:BB:CC:DD:EE:63"); hostname.Broadcast = "192.168.1.255"; hostname.RelayHostId = relayId;
            var noRelay = ValidDevice("No relay", "100.64.0.6", "AA:BB:CC:DD:EE:64");
            var noRelayLocal = ValidDevice("No relay local", "192.168.1.22", "AA:BB:CC:DD:EE:66");
            assert(WakeRouteResolver.Resolve(local, [subnet]) == WakeRoute.Direct, "local subnet host direct");
            assert(WakeRouteResolver.Resolve(localDefaultBroadcast, [subnet]) == WakeRoute.Direct, "local host default broadcast direct");
            assert(WakeRouteResolver.Resolve(tailscale, [subnet]) == WakeRoute.Relay, "tailscale host must relay");
            assert(WakeRouteResolver.Resolve(hostname, [subnet]) == WakeRoute.Direct, "local hostname broadcast direct");
            assert(WakeRouteResolver.Resolve(tailscale, []) == WakeRoute.Relay, "no local subnet must relay");
            assert(WakeRouteResolver.Resolve(noRelay, [subnet]) == WakeRoute.Unavailable, "outside LAN without relay must report unavailable");
            assert(WakeRouteResolver.Resolve(noRelay, []) == WakeRoute.Unavailable, "no relay and no local subnet unavailable");
            assert(WakeRouteResolver.Resolve(noRelayLocal, [subnet]) == WakeRoute.Direct, "no relay on local LAN direct");

            var probeDevice = ValidDevice("Active route", "192.168.1.20", "AA:BB:CC:DD:EE:65", "100.64.0.5");
            MainWindow.ApplyProbe(probeDevice, new ProbeResult(true, true, "100.64.0.5", "100.64.0.5"));
            probeDevice.IsChecking = true;
            assert(probeDevice.StatusLabel == L.T("sprawdzanie") && probeDevice.StatusDetails == L.T("sprawdzanie_statusu"), "checking status label");
            MainWindow.ApplyProbe(probeDevice, new ProbeResult(true, true, "100.64.0.5", "100.64.0.5"));
            assert(!probeDevice.IsChecking && probeDevice.Availability == Reachability.Available && probeDevice.SshAvailable == true && probeDevice.ActiveRoute == AddressRoute.Fallback && probeDevice.ActiveEndpointLabel == L.F("aktywny_adres_zapasowy", "100.64.0.5"), "apply fallback probe");
            assert(probeDevice.HasActiveRouteTag && probeDevice.ActiveRouteTag == L.T("tag_tailscale"), "tailscale route tag");
            MainWindow.ApplyProbe(probeDevice, new ProbeResult(true, true, "192.168.1.20", "192.168.1.20"));
            assert(probeDevice.ActiveRoute == AddressRoute.Lan && probeDevice.ActiveEndpointLabel == L.F("aktywny_adres_lan", "192.168.1.20") && probeDevice.ActiveRouteTag == L.T("tag_lan"), "apply LAN probe");
            MainWindow.ApplyProbe(probeDevice, new ProbeResult(false, false, null, null));
            assert(probeDevice.Availability == Reachability.Unconfirmed && probeDevice.ActiveRoute == AddressRoute.Unknown && !probeDevice.HasActiveRouteTag && probeDevice.ActiveEndpointLabel == L.T("brak_danych_o_aktywnym_adresie"), "apply unknown probe");
            return Task.CompletedTask;
        });
        await check("Relay SSH execution uses fixture, fallback relay and readable exit 127 error", async () =>
        {
            var directory = Path.Combine(root, "relay-ssh"); var hosts = new KnownHosts(new DataStore(directory)); await hosts.LoadAsync();
            var service = new SshService(hosts);
            var credentials = new LoginCredentials("fixture-user", "fixture-password", false, false);
            var relay = ValidDevice("Relay", "127.0.0.1", "AA:BB:CC:DD:EE:70"); relay.SshPort = fixturePort; relay.TimeoutSeconds = 3;
            var target = ValidDevice("Target", "192.168.1.70", "AA:BB:CC:DD:EE:FE"); target.Broadcast = "192.168.1.255"; target.WolPort = 9; target.RelayHostId = relay.Id;
            var command = RelayCommandResolver.Resolve(target);
            try { await service.ExecuteRelayCommandAsync(relay, credentials, command, CancellationToken.None); throw new Exception("unknown relay key accepted"); }
            catch (HostKeyApprovalRequiredException e) { assert(e.Presented.Endpoint == $"[127.0.0.1]:{fixturePort}", "relay key endpoint"); await hosts.TrustAsync(e.Presented); }
            var before = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            var relayResult = await service.ExecuteRelayCommandAsync(relay, credentials, command, CancellationToken.None);
            var after = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            assert(relayResult.Confirmed && relayResult.UsedHost == "127.0.0.1" && relayResult.Message == L.T("serwer_posredni_wykonal_polecenie_wol"), "relay result");
            var newEvents = after.Skip(before.Length).Select(x => JsonDocument.Parse(x).RootElement.Clone()).ToList();
            assert(newEvents.Any(x => x.GetProperty("kind").GetString() == "command" && x.GetProperty("command").GetString() == command), "relay command not delivered exactly");
            assert(newEvents.All(x => x.GetProperty("kind").GetString() != "sudo-input"), "relay sent sudo stdin");
            assert(command == "wakeonlan -i 192.168.1.255 -p 9 AA:BB:CC:DD:EE:FE", "expanded relay command");

            var fallbackHosts = new KnownHosts(new DataStore(Path.Combine(root, "relay-ssh-fallback"))); await fallbackHosts.LoadAsync();
            var fallbackService = new SshService(fallbackHosts);
            var fallbackRelay = ValidDevice("Relay fallback", "127.0.0.2", "AA:BB:CC:DD:EE:71", "127.0.0.1"); fallbackRelay.SshPort = fixturePort; fallbackRelay.TimeoutSeconds = 3;
            try { await fallbackService.ExecuteRelayCommandAsync(fallbackRelay, credentials, command, CancellationToken.None); throw new Exception("unknown fallback relay key accepted"); }
            catch (HostKeyApprovalRequiredException e) { assert(e.Presented.Endpoint == $"[127.0.0.1]:{fixturePort}", "fallback relay endpoint"); await fallbackHosts.TrustAsync(e.Presented); }
            var fallbackBefore = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            var fallbackRelayResult = await fallbackService.ExecuteRelayCommandAsync(fallbackRelay, credentials, command, CancellationToken.None);
            var fallbackAfter = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            assert(fallbackRelayResult.Confirmed && fallbackRelayResult.UsedHost == "127.0.0.1", "fallback relay connection");
            assert(fallbackAfter.Skip(fallbackBefore.Length).Any(x => { using var d = JsonDocument.Parse(x); return d.RootElement.GetProperty("kind").GetString() == "command" && d.RootElement.GetProperty("command").GetString() == command; }), "fallback relay command missing");

            var missingBefore = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            try { await service.ExecuteRelayCommandAsync(relay, credentials with { User = "missing" }, command, CancellationToken.None); throw new Exception("missing wakeonlan reported as success"); }
            catch (RemoteCommandException e) { assert(e.Message == L.T("serwer_posredni_nie_znalazl_polecenia_wakeonlan"), "exit 127 relay message"); }
            var afterMissing = await File.ReadAllLinesAsync(Path.Combine(root, "events.jsonl"));
            assert(afterMissing.Skip(missingBefore.Length).All(x => !x.Contains("sudo-input")), "unexpected sudo input during relay failure");
            try { await service.ExecuteRelayCommandAsync(relay, credentials, "echo x\nid", CancellationToken.None); throw new Exception("multiline relay command accepted"); } catch (ArgumentException) { }
        });
        await check("Subnet arithmetic, ARP parsing and scanner result filtering", async () =>
        {
            var subnet24 = LocalNetworks.Build("Ethernet", IPAddress.Parse("192.168.1.10"), IPAddress.Parse("255.255.255.0"), true)!;
            assert(subnet24.Network.ToString() == "192.168.1.0" && subnet24.Broadcast.ToString() == "192.168.1.255" && subnet24.PrefixLength == 24 && subnet24.Contains(IPAddress.Parse("192.168.1.254")), "/24 arithmetic");
            var subnet25 = LocalNetworks.Build("Ethernet", IPAddress.Parse("192.168.1.130"), IPAddress.Parse("255.255.255.128"), false)!;
            assert(subnet25.Network.ToString() == "192.168.1.128" && subnet25.Broadcast.ToString() == "192.168.1.255" && subnet25.PrefixLength == 25 && LocalNetworks.EnumerateHosts(subnet25).Count == 126, "/25 arithmetic");
            var subnet16 = LocalNetworks.Build("Ethernet", IPAddress.Parse("172.16.5.10"), IPAddress.Parse("255.255.0.0"), false)!;
            assert(subnet16.Network.ToString() == "172.16.0.0" && subnet16.Broadcast.ToString() == "172.16.255.255" && subnet16.PrefixLength == 16, "/16 arithmetic");
            var limited = LocalNetworks.LimitTo24(subnet16);
            assert(limited.PrefixLength == 24 && limited.Network.ToString() == "172.16.5.0" && limited.Broadcast.ToString() == "172.16.5.255" && LocalNetworks.EnumerateHosts(limited).Count == 254, "limit to /24");
            assert(LocalNetworks.Build("Public", IPAddress.Parse("8.8.8.8"), IPAddress.Parse("255.255.255.0"), true) is null, "public subnet built");
            assert(LocalNetworks.Build("Loopback", IPAddress.Parse("127.0.0.1"), IPAddress.Parse("255.0.0.0"), false) is null, "loopback subnet built");
            assert(LocalNetworks.IsPrivateIPv4(IPAddress.Parse("10.0.0.1")) && LocalNetworks.IsPrivateIPv4(IPAddress.Parse("172.16.0.1")) && LocalNetworks.IsPrivateIPv4(IPAddress.Parse("172.31.255.254")) && LocalNetworks.IsPrivateIPv4(IPAddress.Parse("192.168.1.1")) && LocalNetworks.IsPrivateIPv4(IPAddress.Parse("169.254.1.1")), "private ranges");
            assert(!LocalNetworks.IsPrivateIPv4(IPAddress.Parse("172.32.0.1")) && !LocalNetworks.IsPrivateIPv4(IPAddress.Parse("8.8.8.8")) && !LocalNetworks.IsPrivateIPv4(IPAddress.Parse("127.0.0.1")), "public/loopback classified private");
            foreach (var scanSubnet in LocalNetworks.GetScanSubnets())
            {
                assert(scanSubnet.PrefixLength >= 24 && LocalNetworks.EnumerateHosts(scanSubnet).Count <= 254 && LocalNetworks.IsPrivateIPv4(scanSubnet.Network) && LocalNetworks.IsPrivateIPv4(scanSubnet.Broadcast), "scan subnet scope");

                var arpText = """
Interface: 192.168.1.20 --- 0x7
  Internet Address      Physical Address      Type
  192.168.1.1           00-11-22-33-44-55     dynamic
  192.168.1.2           AA-BB-CC-DD-EE-FE     dynamic
  192.168.1.3           aa:bb:cc:dd:ee:fd     dynamic
  192.168.1.4           00-00-00-00-00-00     static
  192.168.1.5           ff-ff-ff-ff-ff-ff     static
  192.168.1.6           01-00-5e-00-00-16     static
  192.168.1.7           00-11-22-33-44       incomplete
  192.168.1.8           GG-11-22-33-44-55     invalid
  999.1.2.3             00-11-22-33-44-66     invalid
? (192.168.1.9) at 00:11:22:33:44:77 [ether] on eth0
""";
                var arp = NetworkScanner.ParseArpTable(arpText);
                assert(arp.Count == 4 && arp["192.168.1.1"] == "00:11:22:33:44:55" && arp["192.168.1.2"] == "AA:BB:CC:DD:EE:FE" && arp["192.168.1.3"] == "AA:BB:CC:DD:EE:FD" && arp["192.168.1.9"] == "00:11:22:33:44:77", "ARP parser filtering");
                assert(NetworkScanner.TryNormalizeMac("aa-bb-cc-dd-ee-fe", out var normalized) && normalized == "AA:BB:CC:DD:EE:FE", "MAC normalization");
                assert(!NetworkScanner.TryNormalizeMac("00-00-00-00-00-00", out _) && !NetworkScanner.TryNormalizeMac("01-00-5E-00-00-16", out _) && !NetworkScanner.TryNormalizeMac("FF-FF-FF-FF-FF-FF", out _), "invalid MAC accepted by scanner");
                var existing = new[] { new Computer { Host = "192.168.1.10", FallbackHost = "100.64.0.5", SshHost = "192.168.1.11", Mac = "AA:BB:CC:DD:EE:FE" } };
                assert(NetworkScanner.IsAlreadyAdded(existing, "192.168.1.99", "aa-bb-cc-dd-ee-fe") && NetworkScanner.IsAlreadyAdded(existing, "192.168.1.10", "") && NetworkScanner.IsAlreadyAdded(existing, "100.64.0.5", "") && NetworkScanner.IsAlreadyAdded(existing, "192.168.1.11", ""), "already-added host/MAC matching");
                assert(!NetworkScanner.IsAlreadyAdded(existing, "192.168.1.12", "00:11:22:33:44:55"), "false already-added match");
                break;
            }

            var fakeSubnet = subnet24;
            var pingHosts = new Dictionary<string, bool> { ["192.168.1.1"] = true, ["192.168.1.10"] = true };
            var arpSample = "  192.168.1.10 00-11-22-33-44-55 dynamic\n  192.168.1.20 00-11-22-33-44-66 dynamic\n";
            var scanner = new NetworkScanner(
                (address, token) => Task.FromResult(pingHosts.GetValueOrDefault(address.ToString())),
                _ => Task.FromResult(arpSample),
                (address, _) => address.ToString() switch
                {
                    "192.168.1.10" => Task.FromResult("printer.local"),
                    "192.168.1.20" => throw new SocketException((int)SocketError.HostNotFound),
                    _ => Task.FromResult("router.local")
                });
            var reports = new List<ScanProgress>();
            var results = await scanner.ScanAsync(fakeSubnet, new SyncProgress<ScanProgress>(reports.Add), CancellationToken.None);
            assert(results.Count == 3, $"scanner result count {results.Count}");
            assert(results[0].Address == "192.168.1.1" && results[0].Mac == "" && !results[0].CanAdd && results[0].HostName == "router.local", "ping-only result");
            assert(results[1].Address == "192.168.1.10" && results[1].Mac == "00:11:22:33:44:55" && results[1].HostName == "printer.local" && results[1].CanAdd && results[1].Broadcast == "192.168.1.255", "ping+ARP result");
            assert(results[2].Address == "192.168.1.20" && results[2].Mac == "00:11:22:33:44:66" && results[2].HostName == "192.168.1.20" && results[2].CanAdd, "ARP-only/fallback DNS result");
            assert(reports.Count == 254 && reports[^1] == new ScanProgress(254, 254), "scanner progress");

            var limitedScanner = new NetworkScanner((_, _) => Task.FromResult(false), _ => Task.FromResult(""), (address, _) => Task.FromResult(address.ToString()));
            var limitedReports = new List<ScanProgress>();
            var empty = await limitedScanner.ScanAsync(subnet16, new SyncProgress<ScanProgress>(limitedReports.Add), CancellationToken.None);
            assert(empty.Count == 0 && limitedReports[^1] == new ScanProgress(254, 254), "/16 scan not limited to 254");
            try { await limitedScanner.ScanAsync(new LocalSubnet("Public", IPAddress.Parse("8.8.8.8"), IPAddress.Parse("255.255.255.0"), IPAddress.Parse("8.8.8.0"), IPAddress.Parse("8.8.8.255"), 24, true), null, CancellationToken.None); throw new Exception("public scan accepted"); } catch (ArgumentException) { }
            using var cancelling = new CancellationTokenSource(50);
            var slowScanner = new NetworkScanner(async (_, token) => { await Task.Delay(5000, token); return true; }, _ => Task.FromResult(""), (_, _) => Task.FromResult(""));
            try { await slowScanner.ScanAsync(fakeSubnet, null, cancelling.Token); throw new Exception("scan cancellation ignored"); } catch (OperationCanceledException) { }
        });
        await RunUiAsync(check, assert, root, fixturePort);
    }

    private static async Task RunUiAsync(Func<string, Func<Task>, Task> check, Action<bool, string> assert, string root, int fixturePort)
    {
        var localizer = Localizer.Current;
        await using var session = HeadlessUnitTestSession.StartNew(typeof(UiTestApp));
        await check("UI editor saves fallback and relay fields and excludes self/disabled relays", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show();
            var target = ValidDevice("Target", "192.168.1.20", "AA:BB:CC:DD:EE:FE");
            var relay = ValidDevice("Relay", "192.168.1.30", "AA:BB:CC:DD:EE:FD");
            var disabled = ValidDevice("Disabled relay", "192.168.1.31", "AA:BB:CC:DD:EE:FC"); disabled.SshEnabled = false;
            var editor = new ComputerEditor(target, null, [relay, disabled, target]);
            var result = editor.ShowDialog<Computer?>(owner);
            var relayInput = editor.FindControl<ComboBox>("RelayInput")!;
            var options = relayInput.ItemsSource!.Cast<RelayOption>().ToList();
            assert(options.Count == 2 && options.Any(x => x.Id is null) && options.Any(x => x.Id == relay.Id) && options.All(x => x.Id != target.Id && x.Id != disabled.Id), "relay options include self/disabled");
            var commandPanel = editor.FindControl<StackPanel>("RelayCommandPanel")!;
            assert(!commandPanel.IsVisible, "relay command panel initially visible");
            editor.FindControl<TextBox>("FallbackHostInput")!.Text = target.Host;
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(editor.IsVisible && editor.FindControl<TextBlock>("ValidationText")!.Text == L.T("adres_zapasowy_musi_byc_inny_niz_adres_glowny"), "fallback duplicate not rejected in editor");
            editor.FindControl<TextBox>("FallbackHostInput")!.Text = "100.64.0.5";
            relayInput.SelectedItem = options.Single(x => x.Id == relay.Id);
            assert(commandPanel.IsVisible, "relay command panel not shown");
            editor.FindControl<TextBox>("RelayCommandInput")!.Text = "wakeonlan {broadcast}";
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(editor.IsVisible && editor.FindControl<TextBlock>("ValidationText")!.Text == L.T("szablon_polecenia_posrednika_wymaga_placeholder_mac"), "bad relay template accepted");
            editor.FindControl<TextBox>("RelayCommandInput")!.Text = "wakeonlan -i {broadcast} -p {port} {mac}";
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var saved = await result;
            assert(saved is not null && saved.FallbackHost == "100.64.0.5" && saved.RelayHostId == relay.Id && saved.RelayCommand == "wakeonlan -i {broadcast} -p {port} {mac}", "editor lost relay/fallback fields");
            owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI main searches fallback/relay and shows active endpoint tooltip", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "ui-extension-search");
            var relay = ValidDevice("RelayNode", "192.168.1.30", "AA:BB:CC:DD:EE:81");
            var target = ValidDevice("Workstation", "192.168.1.20", "AA:BB:CC:DD:EE:82", "100.64.0.5"); target.RelayHostId = relay.Id;
            await new DataStore(directory).WriteAsync("computers.json", new List<Computer> { relay, target });
            var main = new MainWindow(directory) { Width = 900, Height = 650 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var search = main.FindControl<TextBox>("SearchBox")!; var list = main.FindControl<ItemsControl>("DeviceList")!;
            var loadedTarget = list.Items.Cast<Computer>().Single(x => x.Id == target.Id);
            search.Text = "100.64.0.5"; await Task.Delay(20);
            assert(list.Items.Count == 1 && ReferenceEquals(list.Items.Single(), loadedTarget), "fallback search failed");
            search.Text = "RelayNode"; await Task.Delay(20);
            assert(list.Items.Count == 2 && list.Items.Cast<Computer>().Any(x => x.Id == target.Id) && list.Items.Cast<Computer>().Any(x => x.Id == relay.Id), "relay name search failed");
            search.Text = ""; await Task.Delay(20);
            MainWindow.ApplyProbe(loadedTarget, new ProbeResult(true, true, "100.64.0.5", "100.64.0.5"));
            await Task.Delay(40);
            var address = main.GetVisualDescendants().OfType<TextBlock>().First(x => x.Classes.Contains("deviceAddress") && ReferenceEquals(x.DataContext, loadedTarget));
            assert(ToolTip.GetTip(address) as string == loadedTarget.ActiveEndpointLabel && loadedTarget.ActiveEndpointLabel == L.F("aktywny_adres_zapasowy", "100.64.0.5"), $"active tooltip mismatch: {ToolTip.GetTip(address)}");
            MainWindow.ApplyProbe(loadedTarget, new ProbeResult(true, true, "192.168.1.20", "192.168.1.20"));
            await Task.Delay(40);
            assert(ToolTip.GetTip(address) as string == L.F("aktywny_adres_lan", "192.168.1.20"), "LAN tooltip not updated");
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI relay deletion warns with dependent list, No cancels and Yes clears references", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "ui-extension-delete");
            var relay = ValidDevice("RelayNode", "192.168.1.30", "AA:BB:CC:DD:EE:83");
            var dependent = ValidDevice("Dependent PC", "192.168.1.20", "AA:BB:CC:DD:EE:84"); dependent.RelayHostId = relay.Id;
            await new DataStore(directory).WriteAsync("computers.json", new List<Computer> { relay, dependent });
            var main = new MainWindow(directory) { Width = 900, Height = 650 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var list = main.FindControl<ItemsControl>("DeviceList")!;
            var loadedRelay = list.Items.Cast<Computer>().Single(x => x.Id == relay.Id);
            var loadedDependent = list.Items.Cast<Computer>().Single(x => x.Id == dependent.Id);
            var deleteTask = main.DeleteComputerAsync(loadedRelay);
            for (var i = 0; i < 100 && main.OwnedWindows.Count == 0; i++) await Task.Delay(20);
            assert(main.OwnedWindows.Count == 1, "relay deletion prompt absent");
            var prompt = main.OwnedWindows.Single();
            var text = string.Join("\n", prompt.GetVisualDescendants().OfType<TextBlock>().Select(x => x.Text));
            assert(text.Contains("RelayNode") && text.Contains("Dependent PC"), $"deletion prompt lacks dependent list: {text}");
            var no = prompt.GetVisualDescendants().OfType<Button>().Single(x => x.Content?.ToString() == L.T("nie"));
            no.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(!await deleteTask, "No did not cancel deletion");
            assert(list.Items.Count == 2 && loadedDependent.RelayHostId == loadedRelay.Id, "No changed devices");
            deleteTask = main.DeleteComputerAsync(loadedRelay);
            for (var i = 0; i < 100 && main.OwnedWindows.Count == 0; i++) await Task.Delay(20);
            prompt = main.OwnedWindows.Single();
            var yes = prompt.GetVisualDescendants().OfType<Button>().Single(x => x.Content?.ToString() == L.T("tak"));
            yes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(await deleteTask, "Yes did not delete relay");
            assert(list.Items.Count == 1 && loadedDependent.RelayHostId is null, "relay deletion did not clear dependent references");
            var persisted = await new DataStore(directory).ReadAsync("computers.json", () => new List<Computer>(), DeviceValidation.ValidateList);
            assert(persisted.Count == 1 && persisted[0].Id == dependent.Id && persisted[0].RelayHostId is null, "persisted dependent reference not cleared");
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI scan window shows results, marks existing devices and returns selection at small size", () => session.Dispatch(async () =>
        {
            var subnet = LocalNetworks.Build("Ethernet", IPAddress.Parse("192.168.1.10"), IPAddress.Parse("255.255.255.0"), true)!;
            var existing = new[] { new Computer { Name = "Existing", Host = "192.168.1.10", Mac = "00:11:22:33:44:55" } };
            var arp = "  192.168.1.10 00-11-22-33-44-55 dynamic\n  192.168.1.20 00-11-22-33-44-66 dynamic\n";
            var scanner = new NetworkScanner((address, _) => Task.FromResult(address.ToString() is "192.168.1.1" or "192.168.1.10"), _ => Task.FromResult(arp), (address, _) => Task.FromResult(address.ToString() == "192.168.1.20" ? "desktop.local" : address.ToString()));
            var owner = new Window { Width = 900, Height = 700 }; owner.Show();
            var window = new ScanWindow(existing, scanner, [subnet]) { Width = 420, Height = 360 };
            var dialog = window.ShowDialog<ScanSelection?>(owner);
            await Task.Delay(80);
            foreach (var name in new[] { "InterfaceInput", "SystemInput", "ScanButton", "CancelButton", "AddSelectedButton" })
            {
                var control = window.FindControl<Control>(name)!; var point = control.TranslatePoint(new Point(), window)!.Value;
                assert(point.X >= 0 && point.Y >= 0 && point.X + control.Bounds.Width <= window.Bounds.Width + 1 && point.Y + control.Bounds.Height <= window.Bounds.Height + 1, $"scan control clipped: {name} at {point} size {control.Bounds.Size}");
            }
            window.FindControl<Button>("ScanButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var list = window.FindControl<ListBox>("ResultsList")!;
            for (var i = 0; i < 150 && list.Items.Count < 3; i++) await Task.Delay(20);
            var rows = list.Items.Cast<ScanRow>().ToList();
            assert(rows.Count == 3, $"scan window rows {rows.Count}");
            var existingRow = rows.Single(x => x.Address == "192.168.1.10");
            var desktop = rows.Single(x => x.Address == "192.168.1.20");
            var noMac = rows.Single(x => x.Address == "192.168.1.1");
            assert(existingRow.AlreadyAdded && !existingRow.CanSelect && existingRow.Status == L.T("juz_na_liscie"), "existing scan row not marked");
            assert(!noMac.CanSelect && noMac.Status == L.T("brak_adresu_mac"), "MAC-less row selectable");
            assert(desktop.CanSelect && desktop.HostName == "desktop.local" && desktop.MacLabel.Contains("00:11:22:33:44:66"), "scan row data");
            var add = window.FindControl<Button>("AddSelectedButton")!;
            assert(!add.IsEnabled, "add enabled without selection");
            desktop.IsSelected = true;
            assert(add.IsEnabled, "add not enabled after selecting row");
            window.FindControl<ComboBox>("SystemInput")!.SelectedIndex = 2;
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var selection = await dialog;
            assert(selection is not null && selection.System == "Debian" && selection.Hosts.Count == 1 && selection.Hosts[0].Address == "192.168.1.20" && selection.Hosts[0].Mac == "00:11:22:33:44:66" && selection.Hosts[0].Broadcast == "192.168.1.255", "scan selection mismatch");
            owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI header uses three localized icon actions left of Add", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var main = new MainWindow(Path.Combine(root, "ui-header-actions")) { Width = 420, Height = 360 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            assert(main.FindControl<Button>("ConfigMenuButton") is null, "old config menu still present");
            var scan = main.FindControl<Button>("ScanButton")!; var import = main.FindControl<Button>("ImportButton")!; var export = main.FindControl<Button>("ExportButton")!; var add = main.FindControl<Button>("AddButton")!;
            foreach (var (button, key) in new[] { (scan, "skanuj_siec"), (import, "importuj_konfiguracje"), (export, "eksportuj_konfiguracje") })
            {
                assert(button.IsVisible && button.IsEnabled && ToolTip.GetTip(button)?.ToString() == L.T(key), "header action tooltip: " + key);
                assert(AutomationProperties.GetName(button) == L.T(key), "header action automation: " + key);
                assert(button.ContextMenu is null, "header action still opens menu: " + key);
                var point = button.TranslatePoint(new Point(), main)!.Value;
                assert(point.X >= 0 && point.Y >= 0 && point.X + button.Bounds.Width <= main.Bounds.Width + 1 && point.Y + button.Bounds.Height <= main.Bounds.Height + 1, $"header action clipped: {key} at {point} size {button.Bounds.Size}");
            }
            var xs = new[] { scan, import, export, add }.Select(x => x.TranslatePoint(new Point(), main)!.Value.X).ToArray();
            assert(xs[0] < xs[1] && xs[1] < xs[2] && xs[2] < xs[3], $"header action order is not scan/import/export/add: {string.Join(",", xs)}");
            assert(add.TranslatePoint(new Point(add.Bounds.Width, 0), main)!.Value.X <= main.Bounds.Width + 1, "add button clipped");
            localizer.Select("EN_US"); await Task.Delay(30);
            assert(ToolTip.GetTip(scan)?.ToString() == L.T("skanuj_siec") && ToolTip.GetTip(scan)?.ToString() != "Skanuj sieć…", "header tooltip did not localize");
            assert(AutomationProperties.GetName(scan) == L.T("skanuj_siec"), "header automation did not localize");
            localizer.Select("PL"); await Task.Delay(20);
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI search replaces green banner and warning banner stays conditional", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var clean = Path.Combine(root, "ui-search-banner-clean");
            var main = new MainWindow(clean) { Width = 420, Height = 360 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var search = main.FindControl<TextBox>("SearchBox")!; var all = main.FindControl<Button>("AllFilter")!; var status = main.FindControl<Border>("StatusBanner")!;
            var searchPoint = search.TranslatePoint(new Point(), main)!.Value; var allPoint = all.TranslatePoint(new Point(), main)!.Value;
            assert(search.IsVisible && searchPoint.Y < allPoint.Y && main.FindControl<TextBlock>("ResultLabel")!.IsVisible, "search is not at the top above counters");
            assert(searchPoint.X >= 0 && searchPoint.X + search.Bounds.Width <= main.Bounds.Width + 1 && allPoint.Y + all.Bounds.Height <= main.Bounds.Height + 1, "top search or counters clipped");
            assert(!status.IsVisible && string.IsNullOrEmpty(main.FindControl<TextBlock>("BannerText")!.Text), "status banner visible on normal load");
            var info = L.T("sterowanie_w_sieci_lan_wake_on_lan_oraz_bezpieczne_polaczenia_ss");
            assert(!main.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == info), "static green info banner text remains");
            main.Close();

            var broken = Path.Combine(root, "ui-search-banner-warning"); Directory.CreateDirectory(broken);
            await new DataStore(broken).WriteAsync("settings.json", new UserSettings { Theme = "Dark", Language = "PL" });
            await File.WriteAllTextAsync(Path.Combine(broken, "activity.json"), "{broken");
            var warned = new MainWindow(broken) { Width = 900, Height = 650 }; warned.Show();
            for (var i = 0; i < 100 && !warned.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var warning = L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt");
            assert(warned.FindControl<Border>("StatusBanner")!.IsVisible && warned.FindControl<TextBlock>("BannerText")!.Text == warning, "log warning banner not shown");
            localizer.Select("EN_US"); await Task.Delay(40);
            assert(warned.FindControl<TextBlock>("BannerText")!.Text == L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt") && L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt") != warning, $"warning banner did not translate: '{warned.FindControl<TextBlock>("BannerText")!.Text}' vs '{L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt")}' lang {localizer.LanguageCode}");
            localizer.Select("PL"); await Task.Delay(20); warned.Close(); return true;
        }, CancellationToken.None));
        await check("UI activity and settings open inline in the main window", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var directory = Path.Combine(root, "ui-inline-pages");
            var store = new DataStore(directory);
            var log = new ActivityLog(store); await log.LoadAsync(); await log.AppendAsync("Inline PC", "Test", "OK");
            await new SettingsService(directory).SaveAsync("Dark", "PL");
            var main = new MainWindow(directory) { Width = 900, Height = 650 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            assert(main.FindControl<TextBlock>("VersionText")!.Text == BuildInfo.Display, "version missing from sidebar");
            assert(!main.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == L.T("siec_lokalna") || x.Text == L.T("twoj_pulpit_sterowania_lan")), "decorative sidebar panel remains");
            var computers = main.FindControl<Button>("ComputersButton")!; var history = main.FindControl<Button>("HistoryButton")!; var settings = main.FindControl<Button>("SettingsButton")!;
            var mainScroll = main.FindControl<ScrollViewer>("MainScroll")!; var activityScroll = main.FindControl<ScrollViewer>("ActivityScroll")!; var settingsScroll = main.FindControl<ScrollViewer>("SettingsPageScroll")!;
            settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(40);
            assert(main.OwnedWindows.Count == 0 && !mainScroll.IsVisible && !activityScroll.IsVisible && settingsScroll.IsVisible, "settings did not open inline");
            assert(settings.Classes.Contains("selected") && main.FindControl<TextBlock>("PageTitleText")!.Text == L.T("ustawienia") && !main.FindControl<WrapPanel>("HeaderActions")!.IsVisible, "settings page chrome mismatch");
            var inlineAbout = main.FindControl<AboutPanel>("InlineAboutPanel")!;
            assert(inlineAbout.FindControl<SelectableTextBlock>("VersionValue")!.Text == BuildInfo.VersionDisplay && inlineAbout.FindControl<SelectableTextBlock>("BuildValue")!.Text == BuildInfo.BuildId, "inline version/build fields wrong");
            assert(inlineAbout.FindControl<Button>("WebsiteLink")!.Tag as string == "https://bartku.eu" && inlineAbout.FindControl<Button>("GithubLink")!.Tag as string == "https://github.bartku.eu", "inline about links wrong");
            var inlineGrid = inlineAbout.FindControl<Grid>("PanelGrid")!; var inlineSep = inlineAbout.FindControl<Border>("Separator")!;
            assert(inlineAbout.Bounds.Width >= 560 && inlineGrid.RowDefinitions!.Count == 1 && inlineGrid.ColumnDefinitions!.Count == 3 && inlineSep.Width == 1 && double.IsNaN(inlineSep.Height), $"inline about is not wide two-pane: width={inlineAbout.Bounds.Width}");
            var theme = main.FindControl<ComboBox>("SettingsThemeInput")!; var lang = main.FindControl<ComboBox>("SettingsLanguageInput")!;
            var relayInput = main.FindControl<TextBox>("SettingsRelayCommandInput")!;
            assert(relayInput.Text == DeviceValidation.DefaultRelayCommand, "default relay template absent from settings");
            relayInput.Text = "wakeonlan {broadcast}";
            theme.SelectedItem = theme.ItemsSource!.Cast<SettingChoice>().Single(x => x.Code == "Light");
            lang.SelectedItem = lang.ItemsSource!.Cast<SettingChoice>().Single(x => x.Code == "EN_US");
            main.FindControl<Button>("SaveInlineSettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(60);
            assert(!string.IsNullOrEmpty(main.FindControl<TextBlock>("InlineSettingsError")!.Text) && (await new DataStore(directory).ReadAsync("settings.json", () => new UserSettings())).Theme == "Dark", "invalid relay template saved");
            relayInput.Text = "wakeonlan -i {ip} -p {port} {mac}";
            main.FindControl<Button>("SaveInlineSettingsButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(80);
            var saved = await new DataStore(directory).ReadAsync("settings.json", () => new UserSettings());
            assert(Application.Current!.RequestedThemeVariant == ThemeVariant.Light && saved.Theme == "Light" && saved.Language == "EN_US" && saved.RelayCommand == "wakeonlan -i {ip} -p {port} {mac}", "inline settings not saved/applied");
            assert(main.FindControl<TextBlock>("PageTitleText")!.Text == L.T("ustawienia") && L.T("ustawienia") == "Settings", "inline language did not refresh");
            await new SettingsService(directory).SaveAsync("Dark", "PL", "wakeonlan -i {ip} -p {port} {mac}"); await Task.Delay(40);
            history.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(40);
            assert(main.OwnedWindows.Count == 0 && activityScroll.IsVisible && !mainScroll.IsVisible && !settingsScroll.IsVisible, "activity did not open inline");
            assert(history.Classes.Contains("selected") && main.FindControl<TextBlock>("PageTitleText")!.Text == L.T("dziennik_dzialan") && !main.FindControl<WrapPanel>("HeaderActions")!.IsVisible, "activity page chrome mismatch");
            var activityList = main.FindControl<ItemsControl>("ActivityList")!;
            assert(activityList.IsVisible && activityList.Items.Count == 1 && !main.FindControl<TextBlock>("ActivityEmptyText")!.IsVisible, "activity entries not shown inline");
            computers.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(30);
            assert(mainScroll.IsVisible && !activityScroll.IsVisible && !settingsScroll.IsVisible && main.FindControl<WrapPanel>("HeaderActions")!.IsVisible, "computers page did not return");
            assert(computers.Classes.Contains("selected") && !history.Classes.Contains("selected") && !settings.Classes.Contains("selected"), "computers nav not selected");
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI startup probes immediately and renders LAN route tag", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var directory = Path.Combine(root, "ui-startup-probe");
            var device = ValidDevice("Startup probe", "127.0.0.1", "AA:BB:CC:DD:EE:A0"); device.SshPort = fixturePort;
            await new DataStore(directory).WriteAsync("computers.json", new List<Computer> { device });
            var main = new MainWindow(directory) { Width = 900, Height = 650 }; main.Show();
            Computer? loaded = null;
            for (var i = 0; i < 200; i++)
            {
                var items = main.FindControl<ItemsControl>("DeviceList")?.Items;
                if (items is not null && items.Count == 1) { loaded = items.Cast<Computer>().Single(); if (loaded.Availability == Reachability.Available && !loaded.IsChecking) break; }
                await Task.Delay(20);
            }
            assert(loaded is not null && !loaded.IsChecking && loaded.Availability == Reachability.Available && loaded.ActiveRoute == AddressRoute.Lan && loaded.ActiveRouteTag == L.T("tag_lan"), "startup probe did not resolve LAN status/tag");
            await Task.Delay(40);
            assert(main.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == L.T("tag_lan")), "route tag not rendered on card");
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI floating toasts appear and auto-dismiss without top operation panel", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var main = new MainWindow(Path.Combine(root, "ui-toasts")) { Width = 900, Height = 650 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            assert(main.FindControl<Border>("OperationPanel") is null, "top operation panel remains");
            main.ShowToast("Test toast", true, 0.25);
            var stack = main.FindControl<StackPanel>("ToastStack")!;
            assert(stack.Children.Count == 1, "toast not shown");
            await Task.Delay(450);
            assert(stack.Children.Count == 0, "toast did not auto-dismiss");
            main.ShowToast("Sticky error", true, 0);
            assert(stack.Children.Count == 1, "sticky error toast not shown");
            var close = stack.GetVisualDescendants().OfType<Button>().Single(x => AutomationProperties.GetName(x) == L.T("zamknij"));
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(stack.Children.Count == 0, "close button did not dismiss error toast");
            var cancelled = false;
            var busy = main.ShowBusyToast("Busy toast", () => cancelled = true);
            assert(busy is not null && stack.Children.Count == 1, "busy toast not shown");
            await Task.Delay(1250);
            var busyText = stack.GetVisualDescendants().OfType<TextBlock>().First(x => x.Text?.StartsWith("Busy toast") == true).Text ?? "";
            assert(System.Text.RegularExpressions.Regex.IsMatch(busyText, @"^Busy toast · \d+:\d{2}$"), $"busy toast has no elapsed time: {busyText}");
            var cancel = stack.GetVisualDescendants().OfType<Button>().Single(x => x.Content?.ToString() == L.T("anuluj_oczekiwanie"));
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(cancelled, "busy toast cancel did not invoke cancellation");
            busy!.Dismiss();
            assert(stack.Children.Count == 0, "busy toast did not dismiss");
            main.Close(); return true;
        }, CancellationToken.None));
        await check("UI editor has its own floating toast overlay", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var editor = new ComputerEditor { Width = 600, Height = 700 }; editor.Show(); await Task.Delay(40);
            var stack = editor.FindControl<StackPanel>("ToastStack")!;
            editor.Toasts.Show("Editor test toast", true, 0.2);
            assert(stack.Children.Count == 1, "editor toast not shown");
            await Task.Delay(400);
            assert(stack.Children.Count == 0, "editor toast did not auto-dismiss");
            editor.Close(); return true;
        }, CancellationToken.None));
        await check("UI relay template inherits global default and supports override", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var owner = new Window(); owner.Show();
            var editor = new ComputerEditor(null, null, null, null, "wakeonlan -i {ip} -p {port} {mac}");
            var task = editor.ShowDialog<Computer?>(owner); await Task.Delay(40);
            assert(editor.FindControl<TextBox>("RelayCommandInput")!.Text == "wakeonlan -i {ip} -p {port} {mac}", "editor did not inherit global relay template");
            editor.Close(); await task; owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI card actions fill full responsive bottom row with edit/delete top-right", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var directory = Path.Combine(root, "ui-card-actions");
            await new DataStore(directory).WriteAsync("computers.json", new List<Computer> { ValidDevice("Living room", "192.168.1.50", "AA:BB:CC:DD:EE:90") });
            var main = new MainWindow(directory) { Width = 900, Height = 650 }; main.Show();
            for (var i = 0; i < 100 && (!main.FindControl<Button>("AddButton")!.IsEnabled || main.FindControl<ItemsControl>("DeviceList")!.Items.Count == 0); i++) await Task.Delay(20);
            await Task.Delay(80);
            var card = main.GetVisualDescendants().OfType<Border>().First(x => x.Classes.Contains("deviceCard"));
            assert(card.Padding == new Thickness(16, 12) && card.CornerRadius == new CornerRadius(4), $"device card padding/corners: {card.Padding}, {card.CornerRadius}");
            assert(main.FindControl<TextBox>("SearchBox")!.CornerRadius == new CornerRadius(4), "text field corners are not 4 DIP");
            var buttons = card.GetVisualDescendants().OfType<Button>().ToList();
            assert(!buttons.Any(x => x.Content is TextBlock { Text: "⋯" } || x.ContextMenu is not null), "legacy card menu remains");
            var edit = buttons.Single(x => x.Classes.Contains("deviceIcon") && !x.Classes.Contains("danger"));
            var delete = buttons.Single(x => x.Classes.Contains("deviceIcon") && x.Classes.Contains("danger"));
            var editPoint = edit.TranslatePoint(new Point(), card)!.Value; var deletePoint = delete.TranslatePoint(new Point(), card)!.Value;
            assert(editPoint.X > card.Bounds.Width / 2 && deletePoint.X > editPoint.X && editPoint.Y < card.Bounds.Height / 3 && deletePoint.Y < card.Bounds.Height / 3, "edit/delete not in top-right corner");
            assert(delete.TranslatePoint(new Point(delete.Bounds.Width, 0), card)!.Value.X <= card.Bounds.Width + 1, "delete exceeds card");
            var actions = buttons.Where(x => x.Classes.Contains("deviceAction")).ToList();
            var expected = new[] { L.T("wybudz"), L.T("restart_2"), L.T("wylacz_2"), L.T("testuj_polaczenie_ssh") };
            assert(actions.Count == 4, $"card action count {actions.Count}");
            var ordered = actions.OrderBy(x => x.TranslatePoint(new Point(), card)!.Value.X).ToList();
            for (var i = 0; i < expected.Length; i++) assert(AutomationProperties.GetName(ordered[i]) == expected[i], "card action order " + i);
            var left = ordered[0].TranslatePoint(new Point(), card)!.Value.X;
            var right = ordered[^1].TranslatePoint(new Point(ordered[^1].Bounds.Width, 0), card)!.Value.X;
            assert(Math.Abs(left - 16) <= 2 && Math.Abs(right - (card.Bounds.Width - 16)) <= 2, $"bottom actions do not fill row: {left} .. {right} in {card.Bounds.Width}; widths={string.Join(",", ordered.Select(x => $"{x.Bounds.Width:F1}@{x.TranslatePoint(new Point(), card)!.Value.X:F1}"))}");
            var widths = ordered.Select(x => x.Bounds.Width).ToList();
            assert(widths.All(w => Math.Abs(w - widths[0]) <= 1), "card action widths are not equal");
            assert(ordered.All(x => Math.Abs(x.Bounds.Height - 36) <= 0.5), "card action buttons are not 36 DIP high");
            for (var i = 1; i < ordered.Count; i++)
            {
                var gap = ordered[i].TranslatePoint(new Point(), card)!.Value.X - (ordered[i-1].TranslatePoint(new Point(), card)!.Value.X + ordered[i-1].Bounds.Width);
                assert(Math.Abs(gap - 8) <= 1.5, $"card action gap {i} is {gap}");
                assert(Math.Abs(ordered[i].TranslatePoint(new Point(), card)!.Value.Y - ordered[0].TranslatePoint(new Point(), card)!.Value.Y) <= 1, "card actions wrapped out of the single row");
            }
            edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (var i = 0; i < 100 && main.OwnedWindows.Count == 0; i++) await Task.Delay(20);
            assert(main.OwnedWindows.Count == 1, "edit button did not open editor");
            var editor = main.OwnedWindows.Single();
            assert(editor.FindControl<Button>("ForgetCredentialsButton")!.IsVisible, "forget credentials missing from editor");
            editor.Close(); await Task.Delay(20); main.Close();

            var narrow = new MainWindow(directory) { Width = 420, Height = 360 }; narrow.Show();
            for (var i = 0; i < 100 && (!narrow.FindControl<Button>("AddButton")!.IsEnabled || narrow.FindControl<ItemsControl>("DeviceList")!.Items.Count == 0); i++) await Task.Delay(20);
            await Task.Delay(100);
            var narrowCard = narrow.GetVisualDescendants().OfType<Border>().First(x => x.Classes.Contains("deviceCard"));
            assert(narrowCard.Padding == new Thickness(16, 12) && narrowCard.CornerRadius.TopLeft == 4, "narrow device card padding/corners");
            var narrowActions = narrowCard.GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("deviceAction")).OrderBy(x => x.TranslatePoint(new Point(), narrowCard)!.Value.X).ToList();
            assert(narrowActions.Count == 4, "narrow card actions missing");
            var narrowLeft = narrowActions[0].TranslatePoint(new Point(), narrowCard)!.Value; var narrowRight = narrowActions[^1].TranslatePoint(new Point(narrowActions[^1].Bounds.Width, 0), narrowCard)!.Value.X;
            assert(Math.Abs(narrowLeft.X - 16) <= 2 && Math.Abs(narrowRight - (narrowCard.Bounds.Width - 16)) <= 2, $"narrow actions do not fill row: {narrowLeft.X} .. {narrowRight} in {narrowCard.Bounds.Width}");
            assert(narrowActions.All(x => Math.Abs(x.TranslatePoint(new Point(), narrowCard)!.Value.Y - narrowLeft.Y) <= 1 && Math.Abs(x.Bounds.Width - narrowActions[0].Bounds.Width) <= 1), "narrow actions not equal single row");
            assert(narrowActions.All(x => Math.Abs(x.Bounds.Height - 36) <= 0.5), "narrow card action buttons are not 36 DIP high");
            foreach (var button in narrowActions)
            {
                assert(button.TranslatePoint(new Point(), narrowCard)!.Value.X >= 15 && button.TranslatePoint(new Point(button.Bounds.Width, 0), narrowCard)!.Value.X <= narrowCard.Bounds.Width - 15, "narrow action clipped");
                var content = (Viewbox)button.Content!; var contentOrigin = content.TranslatePoint(new Point(), button)!.Value;
                assert(contentOrigin.X >= -0.5 && contentOrigin.Y >= -0.5 && contentOrigin.X + content.Bounds.Width <= button.Bounds.Width + 0.5 && contentOrigin.Y + content.Bounds.Height <= button.Bounds.Height + 0.5, "narrow action content clipped");
            }
            narrow.Close(); return true;
        }, CancellationToken.None));
        await check("UI editor forget credentials invokes callback and clears remembered fields", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show();
            var device = ValidDevice("Remembered", "192.168.1.51", "AA:BB:CC:DD:EE:91"); device.User = "admin"; device.RememberUser = true; device.RememberSecret = true;
            var called = false;
            var editor = new ComputerEditor(device, null, null, () => { called = true; device.RememberSecret = false; device.RememberUser = false; device.User = ""; return Task.CompletedTask; });
            var dialog = editor.ShowDialog<Computer?>(owner); await Task.Delay(40);
            var forget = editor.FindControl<Button>("ForgetCredentialsButton")!; assert(forget.IsVisible, "forget button hidden");
            forget.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(40);
            assert(called && editor.FindControl<CheckBox>("RememberUserInput")!.IsChecked == false && editor.FindControl<TextBox>("UserInput")!.Text == "", "forget callback/fields not cleared");
            editor.Close(); await dialog; owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI relay login shows relay name and both addresses and cancels cleanly", () => session.Dispatch(async () =>
        {
            localizer.Select("PL");
            var owner = new Window(); owner.Show();
            var relay = ValidDevice("RelayNode", "127.0.0.1", "AA:BB:CC:DD:EE:85", "100.64.0.5"); relay.SshPort = fixturePort;
            var hosts = new KnownHosts(new DataStore(Path.Combine(root, "ui-relay-login"))); await hosts.LoadAsync();
            var flow = new SshWorkflow(new CredentialVault(), hosts, new SshService(hosts));
            using var cancellation = new CancellationTokenSource();
            var operation = flow.RunRelayAsync(owner, relay, "wakeonlan -i 192.168.1.255 -p 9 AA:BB:CC:DD:EE:FE", false, cancellation.Token);
            for (var i = 0; i < 100 && owner.OwnedWindows.Count == 0; i++) await Task.Delay(20);
            assert(owner.OwnedWindows.Count == 1, "relay login absent");
            var login = owner.OwnedWindows.Single();
            var address = login.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(x => x.Name == "LoginAddress")?.Text ?? "";
            assert(address.Contains("RelayNode") && address.Contains("127.0.0.1") && address.Contains("100.64.0.5"), $"relay login address wrong: {address}");
            cancellation.Cancel();
            try { await operation; throw new Exception("relay login cancellation ignored"); } catch (OperationCanceledException) { }
            assert(owner.OwnedWindows.Count == 0, "relay login remained open");
            owner.Close(); return true;
        }, CancellationToken.None));
    }
}
