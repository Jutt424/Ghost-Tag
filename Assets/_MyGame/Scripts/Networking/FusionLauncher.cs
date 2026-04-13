using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class FusionLauncher : MonoBehaviour, INetworkRunnerCallbacks
{
    [SerializeField] private NetworkPrefabRef guardBoyPrefab;
    [SerializeField] private NetworkPrefabRef ghostPrefab;
    [SerializeField] private NetworkPrefabRef medKitPrefab;

    [SerializeField] private bool crouchRequested;
    [SerializeField] private bool abilityRequested;
    [SerializeField] private bool healRequested;
    [SerializeField] private bool interactRequested;

    private int playerCount = 0;

    private NetworkRunner runner;

    private void Start()
    {
        Debug.Log("FusionLauncher Start called");
        StartGame();
    }

    private void Update()
    {
        // Latch one-shot actions until the next Fusion input tick consumes them.
        if (Input.GetKeyDown(KeyCode.C))
        {
            crouchRequested = true;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            abilityRequested = true;
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            interactRequested = true;
        }

        if (Input.GetKeyDown(KeyCode.H))
        {
            healRequested = true;
        }

    }

    public async void StartGame()
    {
        runner = gameObject.AddComponent<NetworkRunner>();
        runner.AddCallbacks(this);
        runner.ProvideInput = true;

        await runner.StartGame(new StartGameArgs
        {
            GameMode = GameMode.AutoHostOrClient,
            SessionName = "ghost-tag-room",
            Scene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex),
            SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>()
        });

        Debug.Log("Fusion StartGame called");
    }

   public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
{
    Debug.Log("Player joined: " + player);

       if (runner.IsServer)
    {
        playerCount++;
        NetworkPrefabRef prefabToSpawn = playerCount == 1 ? ghostPrefab : guardBoyPrefab;
        Vector3 spawnPosition = playerCount == 1 ? new Vector3(-2, 0, 0) : new Vector3(2, 0, 0);
        runner.Spawn(prefabToSpawn, spawnPosition, Quaternion.identity, player);
    }

}

    public void SetMobileCrouchPressed(bool value)
    {
        if (value)
        {
            crouchRequested = true;
        }
    }

    public void SetMobileAbilityPressed(bool value)
    {
        if (value)
        {
            abilityRequested = true;
        }
    }

    public void RequestMobileCrouch()
    {
        crouchRequested = true;
    }

    public void RequestMobileAbility()
    {
        abilityRequested = true;
    }


    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        PlayerNetworkInput playerInput = new PlayerNetworkInput();

        Vector2 rawMove = Joystick.input;
        if (rawMove == Vector2.zero)
        {
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            rawMove = new Vector2(x, y);
        }

        Vector3 worldMove = new Vector3(rawMove.x, 0f, rawMove.y);
        if (Camera.main != null)
        {
            Vector3 forward = Camera.main.transform.forward;
            Vector3 right = Camera.main.transform.right;

            forward.y = 0f;
            right.y = 0f;

            forward.Normalize();
            right.Normalize();

            worldMove = forward * rawMove.y + right * rawMove.x;
        }

        worldMove = Vector3.ClampMagnitude(worldMove, 1f);

        playerInput.Move = new Vector2(worldMove.x, worldMove.z);
        playerInput.CrouchPressed = crouchRequested;
        playerInput.AbilityPressed = abilityRequested;
        playerInput.InteractPressed = interactRequested;
        playerInput.HealPressed = healRequested;
        input.Set(playerInput);

        // One-shot actions are consumed by a single network tick.
        crouchRequested = false;
        abilityRequested = false;
        interactRequested = false;
        healRequested = false;
    }
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) {}
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) {}
    public void OnConnectedToServer(NetworkRunner runner) {}
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) {}
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) {}
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) {}
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) {}
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) {}
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) {}
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) {}
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, System.ArraySegment<byte> data) {}
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) {}
    public void OnSceneLoadDone(NetworkRunner runner)
    {
        if (runner.IsServer && medKitPrefab.IsValid)
        {
            runner.Spawn(medKitPrefab, new Vector3(0, 0.5f, 0), Quaternion.identity);
        }
    }
    public void OnSceneLoadStart(NetworkRunner runner) {}
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) {}
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) {}
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) {}
}
