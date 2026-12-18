using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace XRMultiplayer
{
    public enum SceneListEnum
    {
        None = -1,
        Entrance = 0,
        Lobby = 1,
        Construction = 2,
        Manufacturing = 3,
        Prevention_Basic = 4,
        Medical = 5,
    }

    public class NetworkSceneManager : NetworkBehaviour
    {
        [System.Serializable]
        public struct SceneRoomInfo
        {
            [Tooltip("scene ID in Scene build list")]
            public string sceneID;

            [Tooltip("scene name in Scene build list")]
            public string sceneName;
        }

        [SerializeField] private List<SceneRoomInfo> sceneList = new List<SceneRoomInfo>();

        public List<SceneRoomInfo> SceneList { get => sceneList; }

        [SerializeField] private LoadSceneMode loadSceneMode = LoadSceneMode.Single;

        public LoadSceneMode LoadSceneMode { get => loadSceneMode; }

        public CustomEvent<string> onSceneLoaded;

        public CustomEvent<string> onSceneLoadStart;

        public UnityEvent<string> onSceneLoadFailed;

        private readonly HashSet<ulong> m_ClientsFinishedLoading = new HashSet<ulong>();

        private string m_ExpectedSceneName;

        [SerializeField] private WarpController warpController;

        public WarpController WarpController => warpController;

        private string currentSceneName = "Entrance";

        private string lastSceneName = "";

        private void Start()
        {
            currentSceneName = SceneManager.GetActiveScene().name;
            lastSceneName = currentSceneName;
        }

        public void LoadSceneByNameWithWarpFadeOut(string name)
        {
            if (NetworkManager.Singleton == null)
            {
                warpController?.StartFadeOut(name, (sceneName) => { LoadSceneByName(sceneName); });
                return;
            }

            if (NetworkManager.Singleton.IsServer)
            {
                // Tell all clients (including host) to start fade out.
                StartFadeOutOnClientsClientRpc(name);
            }
            else
            {
                // Host only
                // RequestLoadSceneServerRpc(name);
            }
        }

        public void LoadSceneByID(string sceneID)
        {
            SceneRoomInfo? targetScene = null;
            foreach (var scene in sceneList)
            {
                if (scene.sceneID == sceneID)
                {
                    targetScene = scene;
                    break;
                }
            }

            if (targetScene.HasValue)
            {
                if (NetworkManager.Singleton.IsServer)
                {
                    Debug.Log($"[NetworkSceneManager] Loading scene: {targetScene.Value.sceneName}");
                    m_ExpectedSceneName = targetScene.Value.sceneName;
                    m_ClientsFinishedLoading.Clear();

                    NetworkManager.Singleton.SceneManager.LoadScene(targetScene.Value.sceneName,
                        this.loadSceneMode);
                    onSceneLoadStart.Invoke(targetScene.Value.sceneName);
                }
                else
                {
                    Debug.LogWarning("Only the server can initiate scene loading.");
                }
            }
            else
            {
                this.onSceneLoadFailed?.Invoke(targetScene.Value.sceneName);
                Debug.LogError($"Scene with ID {sceneID} not found.");
            }
        }

        public void LoadSceneByName(string sceneName)
        {
            SceneRoomInfo? targetScene = null;
            foreach (var scene in sceneList)
            {
                if (scene.sceneName == sceneName)
                {
                    targetScene = scene;
                    break;
                }
            }

            if (targetScene.HasValue)
            {
                if (NetworkManager.Singleton.IsServer)
                {
                    Debug.Log($"[NetworkSceneManager] Loading scene: {targetScene.Value.sceneName}");
                    m_ExpectedSceneName = targetScene.Value.sceneName;
                    m_ClientsFinishedLoading.Clear();

                    var status = NetworkManager.Singleton.SceneManager.LoadScene(targetScene.Value.sceneName,
                        loadSceneMode);
                    if (status == SceneEventProgressStatus.Started)
                    {
                        onSceneLoadStart.Invoke(sceneName);
                    }
                    else
                    {
                        m_ExpectedSceneName = null;
                        Debug.LogError($"[NetworkSceneManager] Could not load '{sceneName}': {status}");
                        this.onSceneLoadFailed?.Invoke(sceneName);
                        StartFadeInOnClientsClientRpc(currentSceneName);
                    }
                }
                else
                {
                    Debug.LogWarning("Only the server can initiate scene loading.");
                }
            }
            else
            {
                this.onSceneLoadFailed?.Invoke(sceneName);
                Debug.LogError($"Scene with name {sceneName} not found.");
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost)
                    StartFadeInOnClientsClientRpc(currentSceneName);
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            lastSceneName = currentSceneName;
            Debug.Log($"[NetworkSceneManager] Last Scene:{lastSceneName}");
            currentSceneName = scene.name;
            Debug.Log($"[NetworkSceneManager] Local scene loaded: {scene.name}");

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient)
            {
                ClientSceneLoadedServerRpc(scene.name);
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer &&
                NetworkManager.Singleton.IsHost)
            {
                var localId = NetworkManager.Singleton.LocalClientId;
                if (!string.IsNullOrEmpty(m_ExpectedSceneName) && scene.name == m_ExpectedSceneName)
                {
                    if (m_ClientsFinishedLoading.Add(localId))
                    {
                        TryFinishOnServer(scene.name);
                    }
                }
            }
            onSceneLoaded?.Invoke(currentSceneName);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ClientSceneLoadedServerRpc(string sceneName, ServerRpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            Debug.Log($"[NetworkSceneManager] Server received scene-loaded from {clientId}: {sceneName}");

            if (string.IsNullOrEmpty(m_ExpectedSceneName) || sceneName != m_ExpectedSceneName) return;

            if (m_ClientsFinishedLoading.Add(clientId))
            {
                TryFinishOnServer(sceneName);
            }
        }

        private void TryFinishOnServer(string sceneName)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

            int connectedCount = NetworkManager.Singleton.ConnectedClientsList.Count;
            Debug.Log($"[NetworkSceneManager] Loaded count: {m_ClientsFinishedLoading.Count} / {connectedCount}");

            if (m_ClientsFinishedLoading.Count >= connectedCount)
            {
                Debug.Log($"[NetworkSceneManager] All clients finished loading {sceneName}");
                m_ExpectedSceneName = null;
                m_ClientsFinishedLoading.Clear();
                Debug.Log($"[NetworkSceneManager] Unloaded scene: {lastSceneName}");
                StartFadeInOnClientsClientRpc(sceneName);
            }
        }

        private void OnDestroy()
        {
            this.onSceneLoadStart.RemoveAllListeners();
            this.onSceneLoaded.RemoveAllListeners();
            this.onSceneLoadFailed.RemoveAllListeners();
        }

        // ClientRpc: invoked on all clients (and on host as client) to start the fade out.
        [ClientRpc]
        private void StartFadeOutOnClientsClientRpc(string sceneName)
        {
            warpController?.StartFadeOut(sceneName, (sn) =>
            {
                // Host/server will be both client & server: if this instance is server, perform the actual load directly.
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                {
                    LoadSceneByName(sn);
                }
                else
                {
                    // Clients notify the server that their fade-out completed and request the server to load the scene.
                    RequestLoadSceneServerRpc(sn);
                }
            });
        }

        [ClientRpc]
        private void StartFadeInOnClientsClientRpc(string sceneName)
        {
            warpController?.StartFadeIn(sceneName);
        }

        // ServerRpc: clients call this to request the server to start the network scene load.
        [ServerRpc(RequireOwnership = false)]
        private void RequestLoadSceneServerRpc(string sceneName, ServerRpcParams rpcParams = default)
        {
            // Only the server should proceed. Guard against duplicate requests.
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

            if (!string.IsNullOrEmpty(m_ExpectedSceneName))
            {
                // A load is already expected/started, ignore duplicate requests.
                Debug.Log($"[NetworkSceneManager] Ignoring duplicate load request for {sceneName}");
                return;
            }

            Debug.Log($"[NetworkSceneManager] Received load request from client. Server will load: {sceneName}");
            LoadSceneByName(sceneName);
        }
    }
}