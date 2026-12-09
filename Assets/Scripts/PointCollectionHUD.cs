using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PointCollectionHUD : MonoBehaviour
{
    [SerializeField] private RectTransform hudRoot;
    [SerializeField] private GameObject lobbyPanel;
    [SerializeField] private GameObject resultsPanel;
    [SerializeField] private TMP_Text blueScore;
    [SerializeField] private TMP_Text redScore;
    [SerializeField] private TMP_Text timerLabel;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private TMP_Text resultsTitle;
    [SerializeField] private TMP_Text resultsScore;
    [SerializeField] private TMP_Text continueLabel;
    [SerializeField] private GameObject returnToLobbyButton;
    [SerializeField] private RectTransform player1Marker;
    [SerializeField] private RectTransform player2Marker;

    private readonly TMP_Text[] scores = new TMP_Text[GameManager.MaxPlayers];
    private readonly RectTransform[] markers = new RectTransform[GameManager.MaxPlayers];
    private Button onlineContinueButton;

    public void ShowOnlineResults(IReadOnlyList<Character> characters, IReadOnlyList<int> roundPoints,
        IReadOnlyList<int> matchPoints, bool matchFinished, System.Action continueMatch,
        System.Action leave, bool returnToLobby)
    {
        HideRoundPanels();
        int[] order = new int[characters.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        System.Array.Sort(order, (left, right) =>
        {
            int comparison = matchPoints[right].CompareTo(matchPoints[left]);
            return comparison != 0 ? comparison : left.CompareTo(right);
        });

        resultsTitle.text = !matchFinished ? GetRoundTitle(characters, roundPoints)
            : matchPoints[order[0]] == matchPoints[order[1]] ? "Match ends in a tie"
            : $"{characters[order[0]].name} wins the match!";

        var summary = new StringBuilder(matchFinished ? "Final standings" : "Match standings");
        foreach (int slot in order)
        {
            summary.AppendLine();
            summary.Append($"{characters[slot].name}   {matchPoints[slot]} total");
            if (!matchFinished)
                summary.Append($"   +{roundPoints[slot]} this round   |   Score {characters[slot].Points:0.#}");
        }
        if (continueMatch == null)
            summary.Append("\nWaiting for the host");
        resultsScore.text = summary.ToString().TrimEnd();

        onlineContinueButton = continueLabel.GetComponentInParent<Button>(true);
        onlineContinueButton.gameObject.SetActive(continueMatch != null);
        if (continueMatch != null)
        {
            continueLabel.text = matchFinished ? "Play Again" : "Next Minigame";
            onlineContinueButton.onClick = new Button.ButtonClickedEvent();
            onlineContinueButton.onClick.AddListener(() => continueMatch());
        }

        var leaveButton = returnToLobbyButton.GetComponent<Button>();
        returnToLobbyButton.SetActive(true);
        leaveButton.GetComponentInChildren<TMP_Text>(true).text = returnToLobby ? "Return to Lobby" : "Leave Game";
        leaveButton.onClick = new Button.ButtonClickedEvent();
        leaveButton.onClick.AddListener(() => leave());
        if (continueMatch == null)
        {
            var rect = (RectTransform)leaveButton.transform;
            rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);
        }
        resultsPanel.SetActive(true);
    }

    public void SetOnlineContinueAvailable(bool available)
    {
        onlineContinueButton.interactable = available;
    }

    public void HideRoundPanels()
    {
        hudRoot.gameObject.SetActive(false);
        lobbyPanel.SetActive(false);
        resultsPanel.SetActive(false);
    }

    public void SetRoundReady(int playerCount)
    {
        bool ready = playerCount >= 2;
        hudRoot.gameObject.SetActive(ready);
        lobbyPanel.SetActive(!ready);
        resultsPanel.SetActive(false);
        if (!ready)
            return;

        scores[0] = blueScore;
        scores[1] = redScore;
        markers[0] = player1Marker;
        markers[1] = player2Marker;
        for (int index = 2; index < playerCount; index++)
        {
            RectTransform template = (RectTransform)scores[index - 2].transform.parent;
            RectTransform box = Instantiate(template, template.parent);
            box.anchoredPosition = template.anchoredPosition + Vector2.down * (template.rect.height + 4f);
            scores[index] = box.GetComponentInChildren<TMP_Text>();

            RectTransform marker = Instantiate(player1Marker, hudRoot);
            marker.GetComponentInChildren<TMP_Text>().text = $"P{index + 1}";
            markers[index] = marker;
        }
    }

    public void ShowResults(IReadOnlyList<Character> characters, IReadOnlyList<int> roundPoints,
        IReadOnlyList<int> matchPoints, bool hasNextMinigame)
    {
        timerLabel.transform.parent.gameObject.SetActive(false);
        statusLabel.transform.parent.gameObject.SetActive(false);

        int[] order = new int[characters.Count];
        for (int index = 0; index < order.Length; index++)
            order[index] = index;

        System.Array.Sort(order, (left, right) =>
        {
            int comparison = matchPoints[right].CompareTo(matchPoints[left]);
            return comparison != 0 ? comparison : left.CompareTo(right);
        });

        resultsTitle.text = hasNextMinigame
            ? GetRoundTitle(characters, roundPoints)
            : matchPoints[order[0]] == matchPoints[order[1]]
                ? "Match ends in a tie"
                : $"{characters[order[0]].name} wins the match!";

        var summary = new StringBuilder(hasNextMinigame ? "Match standings" : "Final standings");
        int place = 1;
        for (int index = 0; index < order.Length; index++)
        {
            int player = order[index];
            if (index > 0 && matchPoints[player] < matchPoints[order[index - 1]])
                place = index + 1;

            summary.Append('\n').Append(place).Append(". ").Append(characters[player].name)
                .Append("  |  ").Append(matchPoints[player]).Append(" total")
                .Append("  |  +").Append(roundPoints[player]).Append(" this round")
                .Append("  |  Score ").Append(characters[player].Points.ToString("0.#"));
        }

        resultsScore.text = summary.ToString();
        continueLabel.text = hasNextMinigame ? "Next minigame" : "Finish match";
        returnToLobbyButton.SetActive(hasNextMinigame);
        if (!hasNextMinigame)
        {
            RectTransform button = (RectTransform)continueLabel.transform.parent;
            button.anchoredPosition = new Vector2(0f, button.anchoredPosition.y);
        }

        resultsPanel.SetActive(true);
    }

    private static string GetRoundTitle(IReadOnlyList<Character> characters, IReadOnlyList<int> roundPoints)
    {
        int winner = -1;
        for (int index = 0; index < characters.Count; index++)
        {
            if (roundPoints[index] != characters.Count)
                continue;

            if (winner >= 0)
                return "Round ends in a tie";

            winner = index;
        }

        return winner >= 0 ? $"{characters[winner].name} wins the round!" : "Round results";
    }

    public void UpdatePlayer(int index, Character home, Camera camera, Character target)
    {
        scores[index].text = $"{home.name}   {home.Points:0.#}";
        Vector3 screen = camera.WorldToScreenPoint(target.transform.position + Vector3.up * 1.65f);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRoot, screen, null, out Vector2 position))
            markers[index].localPosition = position;
    }

    public void UpdateStatus(int seconds, bool countingDown, string message)
    {
        timerLabel.SetText(countingDown ? "Starts in {0}" : "{0} s", seconds);
        statusLabel.text = message;
    }
}
