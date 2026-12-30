using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using SPTushonka.Common.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using UnityEngine;

namespace Quartermaster.Client;

[BepInPlugin("com.helveticxheros.quartermaster", "HeLveTiCxHeRoS-Quartermaster", "0.3.4")]
[BepInProcess("EscapeFromTarkov.exe")]
[BepInDependency("com.sptushonka.singleplayer", BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency("com.bepis.bepinex.configurationmanager", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    private const string TraderId = "78a100000000000000000001";
    // Only the configured local SPT server is contacted, via the plugin route.
    private const string Route = "/quartermaster/test-access";
    private ConfigEntry<bool>? access;
    private string? profileId;
    private bool confirmed;
    private bool sync;
    private bool loaded;
    private bool completed;
    private bool? requested;
    private Task<string>? pending;
    private string? pendingProfile;
    private float nextCheck;
    public override void Load()
    {
        if (!IL2CPPChainloader.Instance.Plugins.TryGetValue("com.sptushonka.singleplayer", out var sp) ||
            sp.Metadata.Version.ToString() != "5.0.1")
        {
            Log.LogWarning("Quartermaster test access requires SPT 5.0.1.");
            return;
        }
        access = Config.Bind(
            "Quartermaster",
            "Test access",
            false,
            "Only for the active local SPT profile. On: unlock Quartermaster without completing the quest. Off: lock again unless the quest was legitimately completed. Change in main menu, not during a raid. Inventory, money, quest progress and other traders stay unchanged.");
        SetDisplay(false);
        access.SettingChanged += SettingChanged;
        Runner.Owner = this;
        AddComponent<Runner>();
    }
    // Accept explicit toggles only while the active profile is synchronized at the main menu.
    private void SettingChanged(object? sender, EventArgs e)
    {
        if (sync || access == null)
        {
            return;
        }

        if (!loaded || profileId == null || Singleton<GameWorld>.Instance != null || pending != null)
        {
            SetDisplay(confirmed);
            Log.LogWarning("Quartermaster: wait for main menu/profile sync, then try again.");
            return;
        }
        requested = access.Value;
    }
    // Refresh the UI without recursively triggering another user-requested toggle.
    private void SetDisplay(bool value)
    {
        if (access == null)
        {
            return;
        }

        sync = true;
        try
        {
            access.Value = value;
        }
        finally
        {
            sync = false;
        }
    }
    private static Profile? CurrentProfile()
    {
        if (Singleton<GameWorld>.Instance != null)
        {
            return null;
        }

        var group = UnityEngine.Object.FindObjectOfType<EFT.UI.TraderScreensGroup>();
        if (group != null && group.Profile != null)
        {
            return group.Profile;
        }

        var app = UnityEngine.Object.FindObjectOfType<TarkovApplication>();
        return app == null ? null : app.GetProfileForLocalGame();
    }
    // Poll status and send one pending request at a time for the active in-game profile.
    internal void Tick()
    {
        if (access == null)
        {
            return;
        }

        try
        {
            if (pending == null && Time.unscaledTime < nextCheck && !requested.HasValue)
            {
                return;
            }

            var profile = CurrentProfile();
            var id = profile?.ProfileId;
            if (string.IsNullOrEmpty(id))
            {
                loaded = false;
                profileId = null;
                requested = null;
                SetDisplay(false);
                nextCheck = Time.unscaledTime + 2;
                return;
            }
            if (profileId != id)
            {
                profileId = id;
                loaded = false;
                confirmed = false;
                completed = false;
                requested = null;
                SetDisplay(false);
                nextCheck = 0;
            }
            if (pending != null)
            {
                if (!pending.IsCompleted)
                {
                    return;
                }

                var task = pending;
                pending = null;
                if (pendingProfile != id)
                {
                    nextCheck = 0;
                    return;
                }
                try
                {
                    var result = JsonSerializer.Deserialize<Result>(task.GetAwaiter().GetResult());
                    if (result == null || !result.Ok || result.ProfileId != id)
                    {
                        throw new InvalidOperationException(result?.Error ?? "Unexpected server reply.");
                    }

                    var statusChanged = !loaded || confirmed != result.TestEnabled || completed != result.QuestCompleted;
                    confirmed = result.TestEnabled;
                    completed = result.QuestCompleted;
                    loaded = true;
                    SetDisplay(confirmed);
                    if (profile!.TryGetTraderInfo(TraderId, out var trader) && trader != null &&
                        trader.Unlocked != result.Unlocked)
                    {
                        trader.Unlocked = result.Unlocked;
                        trader.OnAvailabilityChangedField?.Invoke();
                    }
                    if (statusChanged)
                    {
                        Log.LogInfo(completed
                            ? "Quartermaster: quest unlock preserved."
                            : confirmed ? "Quartermaster test access enabled." : "Quartermaster test access disabled.");
                    }

                    nextCheck = Time.unscaledTime + 60;
                }
                catch (Exception e)
                {
                    loaded = false;
                    SetDisplay(confirmed);
                    Log.LogWarning("Quartermaster request failed: " + e.Message);
                    nextCheck = Time.unscaledTime + 10;
                }
                return;
            }
            var change = requested;
            requested = null;
            if (change.HasValue && completed)
            {
                SetDisplay(false);
                return;
            }
            pendingProfile = id;
            pending = RequestHandler.PostJsonAsync(Route, JsonSerializer.Serialize(new Request(id, change)));
        }
        catch (Exception e)
        {
            loaded = false;
            requested = null;
            SetDisplay(confirmed);
            nextCheck = Time.unscaledTime + 10;
            Log.LogWarning("Quartermaster profile sync deferred: " + e.Message);
        }
    }
    private sealed record Request(
        [property: JsonPropertyName("profileId")] string ProfileId,
        [property: JsonPropertyName("enabled")] bool? Enabled);
    private sealed record Result(
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("profileId")] string ProfileId,
        [property: JsonPropertyName("testEnabled")] bool TestEnabled,
        [property: JsonPropertyName("unlocked")] bool Unlocked,
        [property: JsonPropertyName("questCompleted")] bool QuestCompleted,
        [property: JsonPropertyName("error")] string? Error);
}
public sealed class Runner : MonoBehaviour
{
    internal static Plugin? Owner;
    public Runner(IntPtr ptr) : base(ptr)
    {
    }
    private void Update() => Owner?.Tick();
}
