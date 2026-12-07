#if UNITYPB_FUSION
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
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

    private void Update()
    {
        bool playing = NetPlayer.Local != null;
        inputCollector.Active = playing && Application.isFocused;

        if (lobbyCamera != null)
            lobbyCamera.gameObject.SetActive(!playing);

        if (playing && !UnityEngine.Device.Application.isMobilePlatform)
            Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 320, 200), GUI.skin.box);

        if (runner == null && !starting)
        {
            GUILayout.Label("Session");
            sessionName = GUILayout.TextField(sessionName);
            if (GUILayout.Button("Quick Play"))
                StartGame(GameMode.AutoHostOrClient);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host"))
                StartGame(GameMode.Host);
            if (GUILayout.Button("Join"))
                StartGame(GameMode.Client);
            GUILayout.EndHorizontal();
        }
        else if (runner != null && runner.IsRunning)
        {
            GUILayout.Label($"{status} · {runner.ActivePlayers.Count()} in");
            GUILayout.Label($"Ping {runner.GetPlayerRtt(runner.LocalPlayer) * 1000:F0} ms");
            if (GUILayout.Button("Leave"))
                runner.Shutdown();
        }

        if (!string.IsNullOrEmpty(status) && (runner == null || !runner.IsRunning))
            GUILayout.Label(status);

        GUILayout.EndArea();
    }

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

    private Transform NextSpawnPoint()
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
