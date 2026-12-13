#if UNITY_STANDALONE_WIN
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SteamLobbyView : MonoBehaviour
{
    private const int LobbiesPerPage = 3;
    private static readonly Color TextColor = new(0.95f, 0.96f, 0.98f);
    private static readonly Color FieldColor = new(0.13f, 0.15f, 0.19f);
    private static readonly Color AccentColor = new(0.21f, 0.33f, 0.52f);
    private SteamLobbyController lobby;
    private TMP_FontAsset font;
    private TMP_Text status;
    private TMP_Text codeLabel;
    private TMP_Text countLabel;
    private TMP_Text readyLabel;
    private TMP_Text[] playerRows;
    private GameObject entryPanel;
    private GameObject rosterPanel;
    private TMP_InputField codeField;
    private Button hostButton;
    private Button joinButton;
    private Button readyButton;
    private Button startButton;
    private bool localReady;
    private GameObject browserPanel;
    private Button refreshButton;
    private Button previousPageButton;
    private Button nextPageButton;
    private Button[] lobbyButtons;
    private TMP_Text[] lobbyLabels;
    private TMP_Text browserStatus;
    private TMP_Text pageLabel;
    private TMP_Text browseLabel;
    private bool browsing;
    private int browserPage;

    public void Initialize(SteamLobbyController controller, TMP_FontAsset lobbyFont)
    {
        lobby = controller;
        font = lobbyFont;
        foreach (Transform child in transform)
            child.gameObject.SetActive(false);

        var panel = (RectTransform)transform;
        panel.sizeDelta = new Vector2(520, 360);
        Label("Title", panel, "Online Lobby", 27, 28, 18, 464, 38);
        status = Label("Status", panel, "", 15, 28, 60, 464, 48);
        status.textWrappingMode = TextWrappingModes.Normal;

        var entry = Place("Lobby Entry", panel, 0, 0, 520, 360);
        entryPanel = entry.gameObject;
        hostButton = MakeButton(entry, "Host Online", 28, 132, 464, AccentColor, lobby.HostFromLobby);
        Label("Lobby ID Label", entry, "Lobby ID from host", 15, 28, 197, 464, 24,
            TextAlignmentOptions.MidlineLeft);
        codeField = MakeCodeField(entry);
        joinButton = MakeButton(entry, "Join Online", 352, 228, 140, AccentColor,
            () => lobby.JoinFromLobby(codeField.text));
        codeField.onSubmit.AddListener(code => lobby.JoinFromLobby(code));
        var browseButton = MakeButton(entry, "Browse Lobbies", 28, 295, 464, FieldColor, ToggleBrowser);
        browseLabel = browseButton.GetComponentInChildren<TMP_Text>(true);
        BuildBrowser(entry);

        var roster = Place("Connected Lobby", panel, 0, 0, 520, 360);
        rosterPanel = roster.gameObject;
        codeLabel = Label("Lobby ID", roster, "", 16, 28, 115, 315, 34, TextAlignmentOptions.MidlineLeft);
        MakeButton(roster, "Copy Lobby ID", 352, 111, 140, FieldColor,
            () => GUIUtility.systemCopyBuffer = lobby.LobbyCode);
        countLabel = Label("Player Count", roster, "", 17, 28, 158, 464, 26, TextAlignmentOptions.MidlineLeft);
        playerRows = new TMP_Text[GameManager.MaxPlayers];
        for (int i = 0; i < playerRows.Length; i++)
            playerRows[i] = Label($"Player {i + 1}", roster, "", 16, 28, 186 + 22 * i, 464, 22,
                TextAlignmentOptions.MidlineLeft);

        MakeButton(roster, "Leave Lobby", 28, 300, 144, FieldColor, lobby.LeaveFromLobby);
        readyButton = MakeButton(roster, "Ready", 188, 300, 144, AccentColor,
            () => lobby.SetReadyFromLobby(!localReady));
        readyLabel = readyButton.GetComponentInChildren<TMP_Text>(true);
        startButton = MakeButton(roster, "Start Game", 348, 300, 144, AccentColor, lobby.StartFromLobby);
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (lobby == null)
            return;

        string code = lobby.LobbyCode;
        bool inLobby = code.Length > 0;
        ((RectTransform)transform).sizeDelta = new Vector2(520, !inLobby && browsing ? 600 : 360);
        status.text = lobby.Status;
        entryPanel.SetActive(!inLobby);
        rosterPanel.SetActive(inLobby);
        if (!inLobby)
        {
            hostButton.interactable = lobby.CanRequestLobby;
            joinButton.interactable = lobby.CanRequestLobby && !string.IsNullOrWhiteSpace(codeField.text);
            codeField.interactable = lobby.CanRequestLobby;
            RefreshBrowser();
            return;
        }

        codeLabel.text = $"Lobby ID  {code}";
        SteamLobbyController.LobbyRoster roster = lobby.Roster;
        int count = roster.Players?.Length ?? 0;
        countLabel.text = $"{count}/{GameManager.MaxPlayers} players connected";
        localReady = false;
        for (int i = 0; i < playerRows.Length; i++)
        {
            playerRows[i].gameObject.SetActive(i < count);
            if (i >= count)
                continue;

            var player = roster.Players[i];
            bool isLocal = player.ConnectionId == roster.LocalConnectionId;
            string name = player.ConnectionId == 0 ? "Host" : $"Player {i + 1}";
            playerRows[i].text = $"{name}{(isLocal ? " (you)" : "")}     {(player.Ready ? "Ready" : "Not ready")}";
            if (isLocal)
                localReady = player.Ready;
        }

        readyLabel.text = localReady ? "Unready" : "Ready";
        readyButton.interactable = count > 0;
        startButton.gameObject.SetActive(lobby.IsHost);
        startButton.interactable = lobby.CanStartFromLobby;
    }

    private void BuildBrowser(RectTransform entry)
    {
        var browser = Place("Lobby Browser", entry, 0, 351, 520, 235);
        browserPanel = browser.gameObject;
        browserStatus = Label("Search Status", browser, "", 15, 28, 0, 315, 38,
            TextAlignmentOptions.MidlineLeft);
        browserStatus.textWrappingMode = TextWrappingModes.Normal;
        refreshButton = MakeButton(browser, "Refresh", 352, 0, 140, FieldColor, RefreshSearch);

        lobbyButtons = new Button[LobbiesPerPage];
        lobbyLabels = new TMP_Text[LobbiesPerPage];
        for (int i = 0; i < LobbiesPerPage; i++)
        {
            int row = i;
            lobbyButtons[i] = MakeButton(browser, $"Lobby {i + 1}", 28, 49 + 46 * i, 464,
                AccentColor, () => JoinBrowserRow(row));
            lobbyLabels[i] = lobbyButtons[i].GetComponentInChildren<TMP_Text>(true);
            lobbyLabels[i].richText = false;
            lobbyLabels[i].overflowMode = TextOverflowModes.Ellipsis;
        }

        previousPageButton = MakeButton(browser, "Previous", 28, 189, 144, FieldColor, () => browserPage--);
        nextPageButton = MakeButton(browser, "Next", 348, 189, 144, FieldColor, () => browserPage++);
        pageLabel = Label("Page", browser, "", 15, 172, 189, 176, 42);
    }

    private void ToggleBrowser()
    {
        browsing = !browsing;
        if (browsing)
            RefreshSearch();
    }

    private void RefreshSearch()
    {
        browserPage = 0;
        lobby.RefreshLobbies();
    }

    private void RefreshBrowser()
    {
        browserPanel.SetActive(browsing);
        browseLabel.text = browsing ? "Hide Lobbies" : "Browse Lobbies";
        if (!browsing)
            return;

        var lobbies = lobby.DiscoveredLobbies;
        int pages = Mathf.CeilToInt(lobbies.Count / (float)LobbiesPerPage);
        browserPage = Mathf.Clamp(browserPage, 0, Mathf.Max(0, pages - 1));
        browserStatus.text = lobbies.Count > 0 ? "Select a lobby to join" : lobby.BrowserStatus;
        refreshButton.interactable = lobby.CanRequestLobby && !lobby.IsRefreshing;
        for (int i = 0; i < LobbiesPerPage; i++)
        {
            int index = browserPage * LobbiesPerPage + i;
            lobbyButtons[i].gameObject.SetActive(index < lobbies.Count);
            if (index >= lobbies.Count)
                continue;
            var entry = lobbies[index];
            lobbyLabels[i].text = $"{entry.Name}   |   {entry.Members}/{entry.Capacity}";
            lobbyButtons[i].interactable = lobby.CanRequestLobby;
        }
        previousPageButton.gameObject.SetActive(pages > 1);
        nextPageButton.gameObject.SetActive(pages > 1);
        previousPageButton.interactable = browserPage > 0;
        nextPageButton.interactable = browserPage + 1 < pages;
        pageLabel.text = pages > 1 ? $"{browserPage + 1} / {pages}" : "";
    }

    private void JoinBrowserRow(int row)
    {
        int index = browserPage * LobbiesPerPage + row;
        if (index >= 0 && index < lobby.DiscoveredLobbies.Count)
            lobby.JoinDiscoveredLobby(lobby.DiscoveredLobbies[index]);
    }

    private TMP_InputField MakeCodeField(RectTransform parent)
    {
        var rect = Place("Lobby ID Input", parent, 28, 228, 308, 42);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = FieldColor;
        var field = rect.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = image;
        var viewport = Place("Text Area", rect, 10, 0, 288, 42);
        viewport.gameObject.AddComponent<RectMask2D>();
        field.textViewport = viewport;
        field.textComponent = Label("Text", viewport, "", 18, 0, 0, 288, 42, TextAlignmentOptions.MidlineLeft);
        var placeholder = Label("Placeholder", viewport, "Paste lobby ID", 18, 0, 0, 288, 42,
            TextAlignmentOptions.MidlineLeft);
        placeholder.color = new Color(0.7f, 0.72f, 0.76f);
        field.placeholder = placeholder;
        field.contentType = TMP_InputField.ContentType.IntegerNumber;
        field.characterLimit = 20;
        return field;
    }

    private Button MakeButton(RectTransform parent, string caption, float x, float y,
        float width, Color color, UnityEngine.Events.UnityAction action)
    {
        var rect = Place(caption, parent, x, y, width, 42);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        button.colors = colors;
        button.onClick.AddListener(action);
        Label("Label", rect, caption, 16, 0, 0, width, 42);
        return button;
    }

    private TMP_Text Label(string objectName, RectTransform parent, string value, float size,
        float x, float y, float width, float height, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = Place(objectName, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.text = value;
        label.alignment = alignment;
        label.color = TextColor;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static RectTransform Place(string objectName, RectTransform parent, float x, float y,
        float width, float height)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
#endif
