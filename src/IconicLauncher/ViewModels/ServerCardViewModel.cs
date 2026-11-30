using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IconicLauncher.Core.Models;
using IconicLauncher.Core.Services;
using IconicLauncher.Core.Utils;
using Serilog;

namespace IconicLauncher.ViewModels;

public enum CardState
{
    Checking,
    Ready,
    UpdateRequired,
    Downloading,
    Launching,
    Running,
    Offline,
    NoModList
}

public sealed partial class ServerCardViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private IReadOnlyList<ModVerificationResult> _verification = Array.Empty<ModVerificationResult>();
    private bool _hasPolled;
    private bool _passwordStateKnown;
    private bool _verifying;

    public ServerEntry Server { get; }
    public string Name => Server.Name;
    public int ModCount => Server.Mods.Count;
    public bool IsCustom { get; }
    public IReadOnlyList<ModVerificationResult> Verification => _verification;

    public event Action? VerificationCompleted;

    public ServerCardViewModel(ServerEntry server, MainViewModel owner, bool isCustom = false)
    {
        Server = server;
        _owner = owner;
        IsCustom = isCustom;
        var saved = owner.LoadServerPassword(server.Id);
        if (saved is { Length: > 0 })
        {
            serverPassword = saved;
            hasSavedPassword = true;
        }
        serverVersion = owner.GetServerCache(server.Id)?.Version;
        UpdateRestartCountdown();
        RefreshBranch();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    [NotifyPropertyChangedFor(nameof(CanJoin))]
    [NotifyPropertyChangedFor(nameof(IsOffline))]
    [NotifyPropertyChangedFor(nameof(CanJoinAnyway))]
    [NotifyPropertyChangedFor(nameof(IsDownloading))]
    [NotifyCanExecuteChangedFor(nameof(JoinCommand))]
    [NotifyCanExecuteChangedFor(nameof(JoinAnywayCommand))]
    private CardState state = CardState.Checking;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayersText))]
    [NotifyPropertyChangedFor(nameof(PingText))]
    private bool online;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayersText))]
    private int players;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayersText))]
    private int maxPlayers;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PingText))]
    private int pingMs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    private int outdatedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    private double downloadPercent;

    [ObservableProperty]
    private string? statusText;

    [ObservableProperty]
    private string? restartText;

    [ObservableProperty]
    private bool isRestartSoon;

    [ObservableProperty]
    private bool passwordProtected;

    [ObservableProperty]
    private bool passwordEntryOpen;

    [ObservableProperty]
    private string serverPassword = "";

    [ObservableProperty]
    private bool hasSavedPassword;

    [ObservableProperty]
    private bool isExperimental;

    [ObservableProperty]
    private string? serverVersion;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    [NotifyPropertyChangedFor(nameof(CanJoin))]
    [NotifyPropertyChangedFor(nameof(CanJoinAnyway))]
    [NotifyPropertyChangedFor(nameof(HasBuildMismatch))]
    [NotifyPropertyChangedFor(nameof(IsBuildBlocked))]
    [NotifyPropertyChangedFor(nameof(IsClientBuildOlder))]
    [NotifyCanExecuteChangedFor(nameof(JoinCommand))]
    [NotifyCanExecuteChangedFor(nameof(JoinAnywayCommand))]
    private GameBuildMatch buildMatch;

    [ObservableProperty]
    private string? buildWarningTitle;

    [ObservableProperty]
    private string? buildWarningText;

    private string? _liveServerVersion;

    public bool HasBuildMismatch => BuildMatch is GameBuildMatch.ClientOlder or GameBuildMatch.ClientNewer;
    public bool IsBuildBlocked => HasBuildMismatch && !IsCustom;
    public bool IsClientBuildOlder => BuildMatch == GameBuildMatch.ClientOlder;

    public void RefreshBuildCheck()
    {
        var env = _owner.Env;
        var client = GameVersion.ReadBuild(IsExperimental ? env?.DayZExpDir : env?.DayZDir);
        var match = _owner.GameBuildCheckEnabled && Online
            ? GameBuildCheck.Compare(client, _liveServerVersion)
            : GameBuildMatch.Unknown;
        string? title = null;
        string? text = null;
        if (match is GameBuildMatch.ClientOlder or GameBuildMatch.ClientNewer
            && client != null && GameVersion.Build(_liveServerVersion) is { } server)
        {
            var game = IsExperimental ? "DayZ Experimental" : "DayZ";
            var mine = GameVersion.Format(client);
            var theirs = GameVersion.Format(server);
            if (match == GameBuildMatch.ClientOlder)
            {
                title = game.ToUpperInvariant() + " UPDATE NEEDED";
                text = $"This server runs {game} {theirs}, yours is {mine}. Update {game} in Steam (OPEN STEAM, then UPDATE), then join. With the old version the game loads and then crashes or kicks you.";
            }
            else
            {
                title = "SERVER NOT UPDATED YET";
                text = $"Your {game} is {mine}, this server still runs {theirs}. Wait until the server restarts on the new version. Joining now loads the game and then crashes or kicks you.";
            }
        }
        if (match != BuildMatch && match != GameBuildMatch.Unknown)
        {
            Log.Information("Game build check for {Server}: {Match} (client {Client}, server {ServerVersion})",
                Server.Name, match, client is null ? "?" : GameVersion.Format(client), _liveServerVersion);
        }
        BuildWarningTitle = title;
        BuildWarningText = text;
        BuildMatch = match;
    }

    [RelayCommand]
    private void OpenSteamGamePage()
    {
        var appId = IsExperimental ? LauncherConstants.DayZExpAppId : LauncherConstants.DayZAppId;
        try
        {
            Process.Start(new ProcessStartInfo("steam://nav/games/details/" + appId) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open the Steam game page");
            StatusText = "Could not open Steam - open it yourself and update DayZ";
        }
    }

    public string Region => ProfileViewModel.HubKeyFor(Server) is { } key ? key.Split('-')[0].ToUpperInvariant() : "";

    public string ExperimentalToolTip => $"Joins with DayZ Experimental{(ServerVersion is { Length: > 0 } v ? " (server runs " + v + ")" : "")} - same Workshop mods, nothing downloads twice";

    partial void OnServerVersionChanged(string? value)
    {
        OnPropertyChanged(nameof(ExperimentalToolTip));
    }

    public void RefreshBranch()
    {
        IsExperimental = GameBranch.UseExperimental(Server, _owner.SettingsService.Settings, _owner.Env, ServerVersion);
    }

    [RelayCommand]
    private void TogglePasswordEntry()
    {
        PasswordEntryOpen = !PasswordEntryOpen;
    }

    [RelayCommand]
    private void ForgetPassword()
    {
        ServerPassword = "";
        HasSavedPassword = false;
        PasswordEntryOpen = false;
        _owner.SaveServerPassword(Server.Id, null);
        StatusText = "Saved password removed";
    }

    [RelayCommand]
    private void MoveUp()
    {
        _owner.MoveServerCard(this, -1);
    }

    [RelayCommand]
    private void MoveDown()
    {
        _owner.MoveServerCard(this, 1);
    }

    [RelayCommand]
    private void ConfirmPassword()
    {
        PasswordEntryOpen = false;
        _owner.SaveServerPassword(Server.Id, ServerPassword);
        HasSavedPassword = ServerPassword.Length > 0;
        StatusText = HasSavedPassword ? "Password saved - it is used automatically when you join" : "Saved password removed";
    }

    public string PlayersText => Online ? $"{Players}/{MaxPlayers}" : "-/-";
    public string PingText => Online ? $"{PingMs} ms" : "--";
    public bool IsOffline => State == CardState.Offline;
    public bool IsDownloading => State == CardState.Downloading;
    public bool CanJoin => State is CardState.Ready or CardState.UpdateRequired && !IsBuildBlocked;
    public bool CanJoinAnyway => State is CardState.Offline or CardState.NoModList && !IsBuildBlocked;

    public string ActionLabel => IsBuildBlocked && State is CardState.Ready or CardState.UpdateRequired or CardState.NoModList
        ? (IsClientBuildOlder ? "UPDATE DAYZ FIRST" : "SERVER NOT UPDATED")
        : State switch
    {
        CardState.Checking => "CHECKING...",
        CardState.Ready => "JOIN SERVER",
        CardState.UpdateRequired => $"UPDATE MODS ({OutdatedCount})",
        CardState.Downloading => $"DOWNLOADING {DownloadPercent:0}%",
        CardState.Launching => "LAUNCHING...",
        CardState.Running => "RUNNING",
        CardState.NoModList => "MOD LIST UNAVAILABLE",
        _ => "OFFLINE"
    };

    public void UpdateRestartCountdown()
    {
        if (Server.RestartIntervalHours <= 0)
        {
            RestartText = null;
            IsRestartSoon = false;
            return;
        }
        var nowUtc = DateTimeOffset.UtcNow;
        var next = ComputeNextRestartUtc(nowUtc);
        if (next is null)
        {
            RestartText = null;
            IsRestartSoon = false;
            return;
        }
        var remaining = next.Value - nowUtc;
        if (remaining < TimeSpan.FromMinutes(1))
        {
            RestartText = "Restart imminent!";
            IsRestartSoon = true;
        }
        else if (remaining <= TimeSpan.FromMinutes(15))
        {
            RestartText = $"Restart in {(int)Math.Ceiling(remaining.TotalMinutes)} min!";
            IsRestartSoon = true;
        }
        else
        {
            var hours = (int)remaining.TotalHours;
            var minutes = remaining.Minutes;
            RestartText = hours > 0 ? $"next restart in {hours}h {minutes}m" : $"next restart in {minutes}m";
            IsRestartSoon = false;
        }
    }

    private DateTimeOffset? ComputeNextRestartUtc(DateTimeOffset nowUtc)
    {
        var interval = Math.Clamp(Server.RestartIntervalHours, 1, 24);
        var anchor = ((Server.RestartAnchorHour % 24) + 24) % 24;
        var tz = ResolveTimeZone();
        var hours = new SortedSet<int>();
        for (var k = 0; k < 24; k++)
        {
            hours.Add((anchor + k * interval) % 24);
        }
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, tz).DateTime;
        for (var day = 0; day <= 2; day++)
        {
            var date = localNow.Date.AddDays(day);
            foreach (var hour in hours)
            {
                var candidate = new DateTime(date.Year, date.Month, date.Day, hour, 0, 0, DateTimeKind.Unspecified);
                if (candidate <= localNow) continue;
                if (tz.IsInvalidTime(candidate)) continue;
                try
                {
                    return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(candidate, tz), TimeSpan.Zero);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Restart time conversion failed for {Server}", Server.Name);
                }
            }
        }
        return null;
    }

    private TimeZoneInfo ResolveTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(Server.RestartTimeZone);
        }
        catch (Exception)
        {
        }
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        }
        catch (Exception)
        {
            return TimeZoneInfo.Local;
        }
    }

    public async Task RefreshStatusAsync(CancellationToken ct = default)
    {
        try
        {
            var status = await _owner.A2S.QueryAsync(Server.Ip, Server.QueryPort, ct);
            Online = status.Online;
            Players = status.Players;
            MaxPlayers = status.MaxPlayers;
            PingMs = status.PingMs;
            _liveServerVersion = status.Online ? status.Version : null;
            if (status.Online)
            {
                PasswordProtected = status.PasswordProtected;
                _passwordStateKnown = true;
                if (!status.PasswordProtected)
                {
                    PasswordEntryOpen = false;
                }
                if (status.Version is { Length: > 0 } version && version != ServerVersion)
                {
                    ServerVersion = version;
                    _owner.RememberServerVersion(Server.Id, version);
                }
            }
            RefreshBranch();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "A2S query failed for {Server}", Server.Name);
            Online = false;
            _liveServerVersion = null;
        }
        RefreshBuildCheck();
        _hasPolled = true;
        if (!Online && State is CardState.Ready or CardState.Checking)
        {
            State = CardState.Offline;
        }
        else if (Online && State == CardState.Offline)
        {
            State = RecomputeState();
        }
    }

    public async Task VerifyAsync()
    {
        if (_verifying) return;
        if (State is CardState.Downloading or CardState.Launching or CardState.Running) return;
        var env = _owner.Env;
        if (env is not { DayZFound: true })
        {
            StatusText = "DayZ installation not found";
            VerificationCompleted?.Invoke();
            return;
        }
        _verifying = true;
        var listNote = "";
        try
        {
            State = CardState.Checking;
            StatusText = null;
            if (Server.ModsFromQuery)
            {
                IReadOnlyList<ModEntry>? queried = null;
                try
                {
                    queried = await _owner.ServerModQuery.QueryModListAsync(Server.Ip, Server.QueryPort);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Live mod list query failed for {Server}", Server.Name);
                }
                if (IsLaunchState()) return;
                if (queried is null)
                {
                    var known = _owner.GetKnownMods(Server);
                    if (known is null)
                    {
                        _verification = Array.Empty<ModVerificationResult>();
                        OutdatedCount = 0;
                        StatusText = "Mod list unavailable - the server did not answer the query";
                        State = CardState.NoModList;
                        OnPropertyChanged(nameof(ModCount));
                        return;
                    }
                    Server.Mods = known.Value.Mods.ToList();
                    listNote = known.Value.Utc is { } utc
                        ? " (mod list from " + utc.ToLocalTime().ToString("dd.MM. HH:mm", CultureInfo.InvariantCulture) + ")"
                        : " (last known mod list)";
                }
                else
                {
                    Server.Mods = queried.ToList();
                    _owner.RememberServerMods(Server.Id, Server.Mods);
                }
                OnPropertyChanged(nameof(ModCount));
            }
            try
            {
                var results = await _owner.Verifier.VerifyAsync(Server, env);
                if (IsLaunchState()) return;
                _verification = results;
                OutdatedCount = results.Count(r => r.State != ModState.Ready);
                StatusText = (OutdatedCount > 0 ? $"{OutdatedCount} of {results.Count} mods need attention" : "All mods verified") + listNote;
                State = RecomputeState();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Mod verification failed for {Server}", Server.Name);
                if (IsLaunchState()) return;
                StatusText = "Mod verification failed - joining may get you kicked";
                State = Online || !_hasPolled ? CardState.Ready : CardState.Offline;
            }
        }
        finally
        {
            _verifying = false;
            VerificationCompleted?.Invoke();
        }
    }

    private bool IsLaunchState()
    {
        return State is CardState.Downloading or CardState.Launching or CardState.Running;
    }

    public async Task<bool> UpdateModsAsync()
    {
        if (Core.Utils.DayZProcess.IsRunning())
        {
            StatusText = "Close DayZ first - mods can only update while the game is not running";
            return false;
        }
        var env = _owner.Env;
        if (env is not { DayZFound: true })
        {
            StatusText = "DayZ installation not found";
            return false;
        }
        if (State is CardState.Downloading or CardState.Launching or CardState.Running) return false;
        if (_owner.Mods.IsUpdatingAll)
        {
            StatusText = "Mods are already updating - wait until the MODS tab finishes";
            return false;
        }
        if (_verification.Count == 0)
        {
            await VerifyAsync();
            if (_verification.Count == 0) return false;
        }
        State = CardState.Downloading;
        DownloadPercent = 0;
        try
        {
            var list = _verification.ToList();
            var progress = new Progress<WorkshopProgress>(OnWorkshopProgress);
            var ok = await _owner.Updater.EnsureModsReadyAsync(list, env, progress);
            _verification = list;
            if (!ok)
            {
                StatusText = "Some mods could not be updated";
            }
            State = CardState.Checking;
            await VerifyAsync();
            return OutdatedCount == 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Workshop update failed for {Server}", Server.Name);
            StatusText = "Mod update failed: " + ex.Message;
            State = CardState.UpdateRequired;
            return false;
        }
    }

    private void OnWorkshopProgress(WorkshopProgress p)
    {
        if (p.BytesTotal > 0)
        {
            DownloadPercent = Math.Min(100.0, p.BytesDownloaded * 100.0 / p.BytesTotal);
        }
        else if (p.TotalMods > 0)
        {
            DownloadPercent = Math.Min(100.0, p.CompletedMods * 100.0 / p.TotalMods);
        }
        var text = p.Phase is { Length: > 0 } phase && p.CurrentModName is { Length: > 0 } name
            ? $"{phase}: {name}"
            : p.Phase ?? p.CurrentModName;
        if (text is { Length: > 0 })
        {
            StatusText = text;
        }
    }

    private CardState RecomputeState()
    {
        if (OutdatedCount > 0) return CardState.UpdateRequired;
        if (!Online && _hasPolled) return CardState.Offline;
        return CardState.Ready;
    }

    [RelayCommand(CanExecute = nameof(CanJoin))]
    private async Task JoinAsync()
    {
        if (State == CardState.UpdateRequired)
        {
            var ready = await UpdateModsAsync();
            if (!ready) return;
        }
        else
        {
            await VerifyAsync();
        }
        if (State == CardState.Ready && OutdatedCount == 0)
        {
            await LaunchAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanJoinAnyway))]
    private Task JoinAnywayAsync()
    {
        return LaunchAsync();
    }

    private async Task LaunchAsync()
    {
        var env = _owner.Env;
        if (env is not { DayZFound: true })
        {
            StatusText = "DayZ installation not found";
            return;
        }
        RefreshBranch();
        RefreshBuildCheck();
        if (IsBuildBlocked)
        {
            StatusText = BuildWarningTitle;
            return;
        }
        if (!await _owner.CheckGraphicsBeforeLaunchAsync())
        {
            return;
        }
        var previous = State;
        State = CardState.Launching;
        LaunchResult result;
        try
        {
            var password = ServerPassword.Length > 0 && (PasswordProtected || !_passwordStateKnown) ? ServerPassword : null;
            RefreshBranch();
            result = _owner.Launcher.Launch(Server, _verification, env, _owner.SettingsService.Settings, password, IsExperimental);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Launch failed for {Server}", Server.Name);
            StatusText = "Launch failed: " + ex.Message;
            State = previous is CardState.Offline or CardState.NoModList ? previous : RecomputeState();
            return;
        }
        if (!result.Started)
        {
            StatusText = result.Error ?? "Launch failed";
            State = previous is CardState.Offline or CardState.NoModList ? previous : RecomputeState();
            return;
        }
        var settings = _owner.SettingsService.Settings;
        settings.LastSelectedServerId = Server.Id;
        try
        {
            _owner.SettingsService.Save();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Saving settings failed");
        }
        _owner.Rpc.SetPlaying(Server.Name);
        if (settings.CloseOnLaunch)
        {
            _owner.RequestExit();
            return;
        }
        State = CardState.Running;
        StatusText = "Game is running";
        await TrackProcessAsync(result.ProcessId);
        _owner.Rpc.SetInLauncher();
        StatusText = null;
        State = previous == CardState.NoModList ? CardState.NoModList : previous == CardState.Offline && !Online ? CardState.Offline : RecomputeState();
    }

    private static async Task TrackProcessAsync(int processId)
    {
        if (processId <= 0) return;
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Tracking the game process failed");
        }
    }
}
