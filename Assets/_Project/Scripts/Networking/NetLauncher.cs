#if UNITYPB_FUSION
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/*
 * Starts or joins a networked game and spawns a body for each player.
 *
 * Host mode: one player's machine is the server and plays as well. Photon's
 * cloud only matches players and relays traffic when a direct connection
 * can't be made, so nobody types an IP address.
 *
 * Quick Play joins the named session if it exists and hosts it if not.
 * Host and Join are there for testing one role on purpose.
 */
[RequireComponent(typeof(NetInputCollector))]
public class NetLauncher : MonoBehaviour, INetworkRunnerCallbacks
{
    [SerializeField] private NetworkObject playerPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private string sessionName = "unitypb-dev";
    [SerializeField] private int maxPlayers = 16;

    [Tooltip("Shown until your own player spawns, then switched off.")]
    [SerializeField] private Camera lobbyCamera;

    private readonly Dictionary<PlayerRef, NetworkObject> players = new Dictionary<PlayerRef, NetworkObject>();

    private NetInputCollector inputCollector;
    private NetworkRunner runner;
    private int nextSpawn;
    private string status = "";
    private bool starting;

    private void Awake() => inputCollector = GetComponent<NetInputCollector>();

    // ---- starting ----

    private async void StartGame(GameMode mode)
    {
        if (starting || runner != null)
            return;

        int buildIndex = SceneManager.GetActiveScene().buildIndex;
        if (buildIndex < 0)
        {
            status = "This scene isn't in Build Settings, so Fusion can't load it. Rebuild the network arena.";
            return;
        }

        starting = true;
        status = $"Starting {mode}...";

        // On its own object: Shutdown destroys the runner's GameObject, and
        // this launcher has to survive that to offer Quick Play again.
        var runnerObject = new GameObject("Network Runner");
        runner = runnerObject.AddComponent<NetworkRunner>();
        runner.ProvideInput = true;
        runner.AddCallbacks(this);

        StartGameResult result = await runner.StartGame(new StartGameArgs
        {
            GameMode = mode,
            // Wrapped so a build cannot join a room running a different protocol.
            // Fusion matches players by session name, so unitypb-dev#p1 and
            // unitypb-dev#p2 are different rooms and an old build simply cannot
            // find a new one. This is the guard that needs no Photon API and so
            // cannot be got wrong; segregating the matchmaking lobby as well
            // means setting Photon's own app version, which is still to do
            // against the imported SDK rather than from memory.
            SessionName = NetVersion.Session(sessionName),
            PlayerCount = maxPlayers,
            Scene = SceneRef.FromIndex(buildIndex),
            SceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>(),
        });

        starting = false;

        if (result.Ok)
        {
            // The protocol is on screen because a mismatch has no other symptom:
            // two builds simply never see each other, which reads as a broken
            // connection rather than as different builds.
            status = $"{(runner.IsServer ? "Hosting" : "Joined")} '{sessionName}'  ·  {NetVersion.Label}";
            return;
        }

        runner = null;
        status = $"Couldn't start: {result.ShutdownReason}";
        Debug.LogWarning($"NetLauncher: StartGame failed: {result.ShutdownReason} {result.ErrorMessage}");
    }

    /// Whether the player has stepped out of the game to the lobby.
    ///
    /// This exists because there was no way out of a running session at all.
    /// The LEAVE button has been on screen the whole time and could not be
    /// clicked: mouse look holds the cursor locked, and a locked cursor
    /// cannot press a uGUI button. In the editor that is annoying; in a build
    /// it means alt+F4 is the only exit, which is how Chris found it.
    ///
    /// So it is the same bargain BuyMenu already strikes in TestArena --
    /// opening the menu takes the input away and gives the cursor back -- and
    /// for the same reason: a menu you cannot point at is a menu you cannot
    /// use. Nothing is paused, because nothing here can be: the simulation is
    /// the host's and a client stepping out does not stop the world.
    public bool MenuOpen { get; private set; }

    /// Open the menu from the on-screen button, which on touch is the only way
    /// in: there is no Escape key on a phone and the cursor is never locked.
    ///
    /// Deliberately not a toggle. The button that opens it is hidden while the
    /// panel is up — the panel has its own way out — and a toggle driven from a
    /// control that is not on screen is a way to get stuck.
    public void OpenMenu()
    {
        if (NetPlayer.Local != null)
            MenuOpen = true;
    }

    private void Update()
    {
        bool playing = NetPlayer.Local != null;

        if (playing && PausePressed())
            MenuOpen = !MenuOpen;

        // Reset rather than remember, so arriving in a fresh session always
        // starts in control of the body.
        if (!playing)
            MenuOpen = false;

        bool controlling = playing && !MenuOpen;

        // Input off while the menu is up, so the click that presses LEAVE is
        // not also a shot, and look does not swing the view behind the panel.
        inputCollector.Active = controlling && Application.isFocused;

        if (lobbyCamera != null)
            lobbyCamera.gameObject.SetActive(!playing);

        // Set both ways round now, not only to Locked. Leaving it alone when
        // not playing was what stranded the cursor: once locked it stayed
        // locked, and only OnShutdown ever released it -- which you needed
        // the cursor to reach.
        //
        // Mobile is excluded entirely: there is no cursor to lock, and no
        // Escape key either, which is fine because a touch build never locks
        // it and so can tap LEAVE at any time.
        if (!UnityEngine.Device.Application.isMobilePlatform)
            Cursor.lockState = controlling ? CursorLockMode.Locked : CursorLockMode.None;
    }

    /// Escape, or Start on a pad. Read as a press edge rather than a level,
    /// because this toggles.
    ///
    /// Read here rather than through NetInputCollector's actions on purpose:
    /// the collector is switched off while the menu is up, so an action it
    /// owned could open the menu and then never close it again.
    private static bool PausePressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && pad.startButton.wasPressedThisFrame;
    }

    /// Out of the game entirely. The lobby needs this because LEAVE only
    /// returns you to the lobby, and from there a standalone build had
    /// nothing to press either.
    public void Quit()
    {
        // Politeness rather than necessity: the process is about to go, and
        // the other peer would time the session out anyway. Asking for a
        // shutdown first gives it a reason instead.
        Leave();

        SceneFlow.Quit();
    }

    // ---- what the lobby reads ----
    //
    // The UI used to live here as OnGUI. It is NetLobbyUI's now, because the
    // Device Simulator does not route input to IMGUI and mobile is a target.
    // This component has no UI in it at all as a result, which is the split
    // that should have existed anyway: a real menu can drive it later without
    // anything being untangled first.

    /// A session is up and simulating.
    public bool IsRunning => runner != null && runner.IsRunning;

    /// StartGame is in flight. Neither this nor IsRunning means the lobby is
    /// idle, which is why the UI asks rather than inferring from one flag.
    public bool IsStarting => starting;

    public string Status => status;

    public int PlayerCount => IsRunning ? runner.ActivePlayers.Count() : 0;

    // GetPlayerRtt returns a double in Fusion 2.1.4. The old OnGUI only got
    // away with it because interpolating a double into a string does not care
    // what type it was.
    public float PingMilliseconds =>
        IsRunning ? (float)(runner.GetPlayerRtt(runner.LocalPlayer) * 1000.0) : 0f;

    /// Settable: Fusion matches players by session name, so typing a
    /// different one is how you get a room of your own. NetVersion.Session
    /// wraps whatever lands here before it reaches Fusion.
    public string SessionName
    {
        get => sessionName;
        set => sessionName = value;
    }

    public void QuickPlay() => StartGame(GameMode.AutoHostOrClient);

    public void HostOnly() => StartGame(GameMode.Host);

    public void JoinOnly() => StartGame(GameMode.Client);

    public void Leave()
    {
        if (runner != null)
            runner.Shutdown();
    }

    /// Set by LeaveToMenu, read by OnShutdown. The scene load has to wait for
    /// the shutdown to finish rather than happen beside it: Fusion's own
    /// scene manager owns the loaded scene, so pulling it out from under a
    /// runner that is still tearing down is asking for trouble. One flag and
    /// the callback is the ordering, with no await to get wrong.
    private bool leavingToMenu;

    /// What LEAVE does: end the session and go back to the front screen.
    ///
    /// The distinction OnShutdown then draws is deliberate. Asked for, you
    /// wanted to leave, so you leave. Not asked for -- a timeout, the host
    /// going away -- and this scene stays up, because the lobby panel is
    /// where the reason is written and whisking it away would turn "the host
    /// quit" into "the game went back to the menu for no reason".
    public void LeaveToMenu()
    {
        if (runner == null)
        {
            SceneFlow.LoadMenu();
            return;
        }

        leavingToMenu = true;
        runner.Shutdown();
    }

    /// For the idle lobby, where there is no session to leave: either you
    /// never started one, or one ended under you.
    public void BackToMenu() => SceneFlow.LoadMenu();

    // ---- players ----

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (!runner.IsServer)
            return;

        Transform point = NextSpawnPoint();
        Vector3 position = point != null ? point.position : Vector3.up;
        Quaternion rotation = point != null ? point.rotation : Quaternion.identity;

        NetworkObject body = runner.Spawn(playerPrefab, position, rotation, player);
        runner.SetPlayerObject(player, body);
        players[player] = body;
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (!players.TryGetValue(player, out NetworkObject body))
            return;

        if (body != null)
            runner.Despawn(body);
        players.Remove(player);
    }

    /// Public so a body can put itself back on one.
    ///
    /// NetRespawn needs a spawn point and cannot hold a reference to one: it
    /// lives on a prefab that Fusion spawns at runtime, and a prefab cannot
    /// reference a scene object. It finds this launcher the same way
    /// NetMarker finds the paintball pool, which is the established answer
    /// here to "a spawned body needs something from the scene".
    ///
    /// Host only in practice -- it is the only machine that moves a body --
    /// so the shared `nextSpawn` cursor is stepped on one machine and there
    /// is nothing for two peers to disagree about.
    public Transform NextSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;
        Transform point = spawnPoints[nextSpawn % spawnPoints.Length];
        nextSpawn++;
        return point;
    }

    // ---- input ----

    public void OnInput(NetworkRunner runner, NetworkInput input) => input.Set(inputCollector.Take());

    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

    // ---- connection ----

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        status = shutdownReason == ShutdownReason.Ok ? "Left the session" : $"Disconnected: {shutdownReason}";
        players.Clear();
        nextSpawn = 0;
        this.runner = null;
        Cursor.lockState = CursorLockMode.None;

        // Only when it was asked for. An unexpected shutdown leaves you here
        // instead, because the status line above is the only place the reason
        // is written -- see LeaveToMenu.
        if (leavingToMenu)
        {
            leavingToMenu = false;
            SceneFlow.LoadMenu();
        }
    }

    public void OnConnectedToServer(NetworkRunner runner) { }

    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) =>
        status = $"Lost the host: {reason}";

    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }

    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) =>
        status = $"Couldn't connect: {reason}";

    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
}
#endif
