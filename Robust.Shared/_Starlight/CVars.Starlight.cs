using System.Collections.Generic;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

// Resharper disable once CheckNamespace
namespace Robust.Shared;

public abstract partial class CVars
{
    /// <summary>
    /// Whether to enable granular metrics in the <see cref="SharedUserInterfaceSystem"/>.
    /// </summary>
    public static readonly CVarDef<bool> MetricsGranularUiSystem =
        CVarDef.Create("metrics.granular_ui_system", false, CVar.SERVERONLY);

    /// <summary>
    /// Whether to collect per-component and per-phase CPU time metrics while building game states in PVS.
    /// Adds two timestamps per generated component state, so keep it off unless investigating.
    /// </summary>
    public static readonly CVarDef<bool> MetricsGranularPvs =
        CVarDef.Create("metrics.granular_pvs", false, CVar.SERVERONLY);

    /// <summary>
    /// Whether to count networked entity events (RaiseNetworkEvent) per event type and direction.
    /// </summary>
    public static readonly CVarDef<bool> MetricsGranularNetEvents =
        CVarDef.Create("metrics.granular_net_events", false, CVar.SERVERONLY);

    /// <summary>
    /// Delay before starting complex clipping recovery for a stuck physics body.
    /// </summary>
    public static readonly CVarDef<float> PhysicsClippingRecoveryStuckDelay =
        CVarDef.Create("physics.clipping_recovery_stuck_delay", 0.5f, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    /// Maximum distance searched when recovering a clipped physics body. Larger values can increase search cost.
    /// </summary>
    public static readonly CVarDef<float> PhysicsClippingRecoveryMaxDistance =
        CVarDef.Create("physics.clipping_recovery_max_distance", 5f, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    /// Distance within which all valid samples may be checked during clipping recovery.
    /// </summary>
    public static readonly CVarDef<float> PhysicsClippingRecoveryFullScanDistance =
        CVarDef.Create("physics.clipping_recovery_full_scan_distance", 2f, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    /// Maximum samples checked per ring outside the full-scan distance during clipping recovery.
    /// </summary>
    public static readonly CVarDef<int> PhysicsClippingRecoveryMaxOuterRingSamples =
        CVarDef.Create("physics.clipping_recovery_max_outer_ring_samples", 8, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    /// Maximum map collision queries performed by one complex clipping recovery search.
    /// </summary>
    public static readonly CVarDef<int> PhysicsClippingRecoveryMaxCollisionQueries =
        CVarDef.Create("physics.clipping_recovery_max_collision_queries", 128, CVar.ARCHIVE | CVar.REPLICATED | CVar.SERVER);

    /// <summary>
    /// Console commands (MsgConCmd) a client may send per second on average. 0 disables the limit.
    /// Content UI sends commands from buttons, so keep it generous.
    /// </summary>
    public static readonly CVarDef<float> ConsoleCommandRate =
        CVarDef.Create("con.cmd_rate", 20f, CVar.SERVERONLY);

    /// <summary>
    /// Console commands a client may send in a burst before <see cref="ConsoleCommandRate"/> applies.
    /// </summary>
    public static readonly CVarDef<int> ConsoleCommandBurst =
        CVarDef.Create("con.cmd_burst", 60, CVar.SERVERONLY);

    /// <summary>
    /// Console completion requests (MsgConCompletion) a client may send per second on average. 0 disables the limit.
    /// The client sends one per keystroke while typing in the console.
    /// </summary>
    public static readonly CVarDef<float> ConsoleCompletionRate =
        CVarDef.Create("con.completion_rate", 15f, CVar.SERVERONLY);

    /// <summary>
    /// Console completion requests a client may send in a burst before <see cref="ConsoleCompletionRate"/> applies.
    /// </summary>
    public static readonly CVarDef<int> ConsoleCompletionBurst =
        CVarDef.Create("con.completion_burst", 40, CVar.SERVERONLY);

    /// <summary>
    /// Command list requests (MsgConCmdReg) a client may send per minute on average. 0 disables the limit.
    /// The client normally sends it once per connection.
    /// </summary>
    public static readonly CVarDef<float> ConsoleRegistrationRatePerMinute =
        CVarDef.Create("con.registration_rate", 2f, CVar.SERVERONLY);

    /// <summary>
    /// Command list requests a client may send in a burst before <see cref="ConsoleRegistrationRatePerMinute"/> applies.
    /// </summary>
    public static readonly CVarDef<int> ConsoleRegistrationBurst =
        CVarDef.Create("con.registration_burst", 3, CVar.SERVERONLY);

    /// <summary>
    /// Mode with which to handle ADDITIONAL authentication on the server.
    /// </summary>
    public static readonly CVarDef<int> AdditionalAuthMode =
        CVarDef.Create("auth.additionalmode", (int)Network.AdditionalAuthModes.Disabled, CVar.SERVERONLY);

    /// <summary>
    /// Authentication server address for discord.
    /// </summary>
    public static readonly CVarDef<string> StarlightAPIServer =
        CVarDef.Create("auth.starlightapiserver", AuthManager.DefaultStarlightAPI, CVar.SERVERONLY);

    /// <summary>
    /// Speaker layout to render audio for. One of: auto, mono, stereo, headphones, quad, 5.1, 7.1.
    /// "auto" lets OpenAL pick based on the OS configuration. Forcing "stereo" or "headphones" fixes missing
    /// sounds (e.g. voices in the center channel) when the OS reports a surround layout that isn't really there.
    /// </summary>
    public static readonly CVarDef<string> AudioOutputMode =
        CVarDef.Create("audio.output_mode", "auto", CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// When no specific <see cref="AudioDevice"/> is selected, switch along when the OS default output changes
    /// (e.g. headphones plugged in).
    /// </summary>
    public static readonly CVarDef<bool> AudioFollowDefaultDevice =
        CVarDef.Create("audio.follow_default_device", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Draw lines (DrawLine, line primitives, circle outlines) anti-aliased instead of as aliased GL lines.
    /// </summary>
    public static readonly CVarDef<bool> DisplaySmoothLines =
        CVarDef.Create("display.smooth_lines", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// If true, replay checkpoints are stored compressed (keyframes + deltas) in a temporary file and only loaded
    /// on demand, instead of keeping every checkpoint as a full game state in RAM.
    /// </summary>
    public static readonly CVarDef<bool> ReplayCheckpointDiskCache =
        CVarDef.Create("replay.checkpoint_disk_cache", true, CVar.CLIENTONLY);

    /// <summary>
    /// How many checkpoints may be resident in memory at once when <see cref="ReplayCheckpointDiskCache"/> is on.
    /// Each one is a full copy of the world's entity states. The store additionally keeps a decoding cursor at the most
    /// recently loaded checkpoint, so jumping back to it again is cheap even with 1.
    /// </summary>
    public static readonly CVarDef<int> ReplayCheckpointsResident =
        CVarDef.Create("replay.checkpoints_resident", 1, CVar.CLIENTONLY);

    /// <summary>
    /// Minimum time (in milliseconds) the replay loading job may run per frame before yielding to render the loading
    /// screen. Content may request a shorter slice (e.g. one 60 FPS frame), which leaves the loader idle for most of
    /// the time while vsync/rendering runs.
    /// </summary>
    public static readonly CVarDef<int> ReplayLoadTimeSlice =
        CVarDef.Create("replay.load_time_slice_ms", 100, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Maximum decompressed size (in megabytes) of one replay data block.
    /// </summary>
    public static readonly CVarDef<int> ReplayMaxBlockSize =
        CVarDef.Create("replay.max_block_size_mb", 512, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Maximum total size (in megabytes) of replay data blocks that are being decoded in parallel or waiting to be
    /// consumed while a replay loads.
    /// </summary>
    public static readonly CVarDef<int> ReplayLoadMemoryBudget =
        CVarDef.Create("replay.load_memory_budget_mb", 1024, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Fixes vertex colors passed through <c>DrawPrimitives</c> (circles, polygons, gradients) being converted from
    /// sRGB to linear twice, which made them come out much darker than the requested color.
    /// </summary>
    public static readonly CVarDef<bool> DisplayPrimitiveColorFix =
        CVarDef.Create("display.primitive_color_fix", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Load RenderDoc into the client before the window and GL context are created, so frames can be captured
    /// with its hotkey (F12 / Print Screen) or the <c>renderdoc_capture</c> command. Read once at startup.
    /// The library is taken from <c>ROBUST_RENDERDOC_PATH</c>, else from the default RenderDoc install.
    /// </summary>
    public static readonly CVarDef<bool> DisplayRenderDoc =
        CVarDef.Create("display.renderdoc", false, CVar.CLIENTONLY);

    /// <summary>
    /// Maximum bytes used by incomplete Lidgren fragment groups across all connections.
    /// Caps reassembly memory no matter how many connections an attacker opens.
    /// </summary>
    public static readonly CVarDef<int> NetMaxFragmentReassemblyBytes =
        CVarDef.Create("net.max_fragment_reassembly_bytes", 512 * 1024 * 1024, CVar.ARCHIVE);

    /// <summary>
    /// Seconds a connecting client has to send its login messages (MsgLoginStart and MsgEncryptionResponse),
    /// counted from the moment the Lidgren connection is established. The client contacts the auth server
    /// in between, so this should not be too short. 0 disables the timeout.
    /// </summary>
    public static readonly CVarDef<float> NetHandshakeLoginTimeout =
        CVarDef.Create("net.handshake_login_timeout", 60f, CVar.SERVERONLY);

    /// <summary>
    /// Seconds a client has to finish the post-login handshake (string table and transfer channel setup)
    /// after login succeeded. A client without a cached string table downloads it here, so keep it generous.
    /// 0 disables the timeout.
    /// </summary>
    public static readonly CVarDef<float> NetHandshakeSetupTimeout =
        CVarDef.Create("net.handshake_setup_timeout", 120f, CVar.SERVERONLY);

    /// <summary>
    /// Largest message in bytes a client may send to the server, larger ones get it disconnected. 0 disables the limit.
    /// Does not apply to uploads.
    /// </summary>
    public static readonly CVarDef<int> NetMaxClientMessageSize =
        CVarDef.Create("net.max_client_message_size", 128 * 1024, CVar.SERVERONLY);

    /// <summary>
    /// Message bytes a client may send to the server per second on average, going over it gets it disconnected.
    /// 0 disables the limit. Does not apply to uploads.
    /// </summary>
    public static readonly CVarDef<int> NetClientMessageRate =
        CVarDef.Create("net.client_message_rate", 128 * 1024, CVar.SERVERONLY);

    /// <summary>
    /// Message bytes a client may send in a burst before <see cref="NetClientMessageRate"/> applies.
    /// </summary>
    public static readonly CVarDef<int> NetClientMessageBurst =
        CVarDef.Create("net.client_message_burst", 512 * 1024, CVar.SERVERONLY);

    /// <summary>
    /// Max amount of ACZ downloads (<c>POST /download</c>) streamed at the same time by the HTTP status server.
    /// </summary>
    public static readonly CVarDef<int> StatusMaxDownloadConnections =
        CVarDef.Create("status.max_download_connections", 8, CVar.SERVERONLY);

    /// <summary>
    /// Max amount of ACZ downloads waiting for a free download slot.
    /// Further downloads are rejected with 503 right away. Read when the status server starts.
    /// </summary>
    public static readonly CVarDef<int> StatusDownloadQueueSize =
        CVarDef.Create("status.download_queue_size", 32, CVar.SERVERONLY);

    /// <summary>
    /// Seconds an ACZ download may wait for a free download slot before it is rejected with 503.
    /// </summary>
    public static readonly CVarDef<int> StatusDownloadQueueTimeout =
        CVarDef.Create("status.download_queue_timeout", 60, CVar.SERVERONLY);

    /// <summary>
    /// Max amount of ACZ downloads (active and waiting) from one IP address. 0 disables the limit.
    /// </summary>
    public static readonly CVarDef<int> StatusMaxDownloadConnectionsPerIp =
        CVarDef.Create("status.max_download_connections_per_ip", 0, CVar.SERVERONLY);

    /// <summary>
    /// Seconds a client has to send the whole request body to the HTTP status server, counted from the first read.
    /// The request is aborted when it runs out. 0 disables the limit.
    /// </summary>
    public static readonly CVarDef<int> StatusRequestBodyTimeout =
        CVarDef.Create("status.request_body_timeout", 30, CVar.SERVERONLY);

    /// <summary>
    /// Seconds a single write of the HTTP status server response may stall before the request is aborted.
    /// </summary>
    public static readonly CVarDef<int> StatusWriteStallTimeout =
        CVarDef.Create("status.write_stall_timeout", 30, CVar.SERVERONLY);

    /// <summary>
    /// Seconds to wait for the response to a remote ViewVariables path request (vvread, vvwrite, vvinvoke and
    /// path completion) before it fails. 0 disables the timeout.
    /// </summary>
    public static readonly CVarDef<float> ViewVariablesPathRequestTimeout =
        CVarDef.Create("vv.path_request_timeout", 30f);
}

/// <summary>
/// Replicated cvars that exist only in the Starlight engine.
/// They are left out of replays because the official engine cannot load replays that mention unregistered cvars.
/// </summary>
internal static class StarlightReplicatedCVars
{
    private static readonly HashSet<string> Names =
    [
        CVars.PhysicsClippingRecoveryStuckDelay.Name,
        CVars.PhysicsClippingRecoveryMaxDistance.Name,
        CVars.PhysicsClippingRecoveryFullScanDistance.Name,
        CVars.PhysicsClippingRecoveryMaxOuterRingSamples.Name,
        CVars.PhysicsClippingRecoveryMaxCollisionQueries.Name,
    ];

    public static bool IsForkOnly(string name) => Names.Contains(name);

    /// <summary>
    /// Returns the list without fork-only cvars. The same list is returned when there is nothing to remove.
    /// </summary>
    public static List<(string name, object value)> WithoutForkOnly(List<(string name, object value)> vars)
    {
        if (!vars.Exists(x => Names.Contains(x.name)))
            return vars;

        return vars.FindAll(x => !Names.Contains(x.name));
    }
}
