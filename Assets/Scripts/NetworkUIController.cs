using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class NetworkUIController : MonoBehaviour {
    [Header("Network UI")]
    public InputField ipInput;
    public InputField portInput;
    public Button hostBtn;
    public Button connectBtn;
    public Text statusText;

    [Header("Game UI")]
    public Button startPlay;

    [Header("Innit UI")]
    public InputField widthInput;
    public InputField heightInput;
    public Button innitGame;

    [Header("Panels")]
    public GameObject mainMenuPanel;
    public GameObject multiplayerPanel;
    public GameObject unitPanel;
    public GameObject innitPanel;

    [Header("Buttons")]
    public Button singlePlayer;
    public Button multiPlayer;
    [Header("Unit Panel")]
    public ActionPanel actionPanel;

    [Header("Other")]
    public GameObject Mapper;

    // TCP Sockets
    private Server server;
    private ClientConnection connection;
    private ClientLogic clientLogic;

    // Backend logic
    private ServerLogic serverLogic;
    private MapManager MapScript;

    void Start() {
        MapScript = Mapper.GetComponent<MapManager>();
        InitClient();

        hostBtn.onClick.AddListener(() => StartHost());
        connectBtn.onClick.AddListener(() => _ = StartClient());
        startPlay.onClick.AddListener(StartGame);
        innitGame.onClick.AddListener(ShowInnit);

        singlePlayer.onClick.AddListener(() => StartHost()); // illusion
        multiPlayer.onClick.AddListener(ShowMultiplayer);

        if (actionPanel != null) {
            actionPanel.OnAbilityPicked += MapScript.BeginAbility;
            MapScript.OnSelectionChanged += HandleSelectionChanged;
            MapScript.OnAbilityModeChanged += actionPanel.Highlight;
        } else {
            Debug.LogWarning("[UI] Action Panel is not assigned in NetworkUIController.");
        }

        ShowMainMenu();
        ipInput.text = PlayerPrefs.GetString("LastIP", ipInput.text);
        portInput.text = PlayerPrefs.GetString("LastPort", string.IsNullOrEmpty(portInput.text) ? "7777" : portInput.text);
    }

    void Update() {
        if (Input.GetKeyDown(KeyCode.Escape)) {
            OnQuitPressed();
            ShowMainMenu();
        }

        MapScript.GetClickedTile();
        server?.Tick(Time.deltaTime);
    }

    public void ShowMainMenu() {    mainMenuPanel.SetActive(true);  multiplayerPanel.SetActive(false); innitPanel.SetActive(false); unitPanel.SetActive(false); }
    public void ShowMultiplayer() { mainMenuPanel.SetActive(false); multiplayerPanel.SetActive(true);  innitPanel.SetActive(false); unitPanel.SetActive(false); }
    public void ShowInnit() {       mainMenuPanel.SetActive(false); multiplayerPanel.SetActive(false); innitPanel.SetActive(true);  unitPanel.SetActive(false); }
    public void ShowGame() {        mainMenuPanel.SetActive(false); multiplayerPanel.SetActive(false);  innitPanel.SetActive(false); unitPanel.SetActive(true); Screen.sleepTimeout = SleepTimeout.NeverSleep; }

    private void InitClient() {
        clientLogic?.Dispose();
        connection?.Dispose();

        connection = new ClientConnection();
        clientLogic = new ClientLogic(MapScript, connection);
        clientLogic.OnServerError += HandleServerError;
        clientLogic.OnDisconnected += HandleDisconnected;
    }

    // Buttons only for the units of the local player.
    private void HandleSelectionChanged(NetUnit unit) {
        if (unit != null && unit.playerIdx == clientLogic.LocalPlayerId)
            actionPanel.Show(UnitDefs.Get(unit.type));
        else
            actionPanel.Hide();
    }

    private void HandleServerError(string message) {
        statusText.text = message;
    }

    private void HandleDisconnected() {
        // Host closed / connection lost (or we left ourselves): back to the menu.
        statusText.text = "Disconnected";
        MapScript.ResetWorld();
        ShowMainMenu();
        SetButtonsInteractable(true);
    }

    private bool TryGetPort(out int port) {
        if (int.TryParse(portInput.text, out port) && port > 0 && port <= 65535)
            return true;

        statusText.text = "Invalid port";
        return false;
    }

    void StartGame() {
        if (!int.TryParse(widthInput.text, out int width) || !int.TryParse(heightInput.text, out int height)) {
            statusText.text = "Invalid map size";
            return;
        }

        clientLogic.RequestMap(width, height);
        ShowGame();
    }

    async void StartHost() {
        if (!TryGetPort(out int port)) return;

        SetButtonsInteractable(false);
        statusText.text = "Starting host on " + GetLocalIPAddress() + ":" + port;

        try {
            server?.Dispose();
            server = new Server();
            server.start(port);
            await StartLocalClient(port);
        } catch (Exception ex) {
            // e.g. the port is already in use
            Debug.LogError("[UI] Cannot start host: " + ex.Message);
            server?.Dispose();
            server = null;
            statusText.text = "Cannot start host: " + ex.Message;
            SetButtonsInteractable(true);
            ShowMainMenu();
        }
    }

    async Task StartLocalClient(int port) {
        InitClient();

        bool connected = await connection.ConnectAsync("127.0.0.1", port);
        SetButtonsInteractable(true);

        if (connected) {
            statusText.text = GetLocalIPAddress() + ':' + port;
        } else {
            server?.Dispose();
            server = null;
            statusText.text = "Server stopped";
            ShowMainMenu();
        }
    }

    async Task StartClient() {
        if (!TryGetPort(out int port)) return;

        SetButtonsInteractable(false);
        statusText.text = "Connecting...";

        try {
            InitClient();

        string ip = ipInput.text.Trim();
            bool connected = await connection.ConnectAsync(ip, port);

            if (connected) {
                // the next time the address is already there
                PlayerPrefs.SetString("LastIP", ip);
                PlayerPrefs.SetString("LastPort", portInput.text);
                PlayerPrefs.Save();
            }

            SetButtonsInteractable(true);

            if (connected) {
                statusText.text = "Connected to host";
                ShowGame();
            } else {
                statusText.text = "Host stopped / Disconnected";
                ShowMainMenu();
            }
        } catch (Exception ex) {
            Debug.LogError("[UI] Cannot connect: " + ex.Message);
            statusText.text = "Cannot connect: " + ex.Message;
            SetButtonsInteractable(true);
            ShowMainMenu();
        }
    }

    // --- Helpers ---
    public string GetLocalIPAddress() {
        string localIP = "127.0.0.1";
        try {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList) {
                if (ip.AddressFamily == AddressFamily.InterNetwork) {
                    localIP = ip.ToString();
                    break;
                }
            }
        } catch { }
        return localIP;
    }

    public void OnQuitPressed() {
        if (mainMenuPanel.activeSelf) {
            Debug.Log("bye");
            Application.Quit();
        } else {
            statusText.text = "Closing...";
            if (server != null) {
                server.Dispose();
                server = null;
            }

            if (connection != null) {
                connection.Disconnect();
            }

            MapScript.ResetWorld();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }
    }

    void SetButtonsInteractable(bool state) {
        MainDispatcher.Enqueue(() => {
            hostBtn.interactable = state;
            connectBtn.interactable = state;
        });
    }

    void OnDestroy() {
        clientLogic?.Dispose();
        connection?.Dispose();
        server?.Dispose();
    }
}