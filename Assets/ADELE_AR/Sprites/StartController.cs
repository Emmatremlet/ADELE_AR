using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SartController : MonoBehaviour
{
    // ---------------- UI refs ----------------
    [Header("UI References")]
    public Image bitmapImage;             // plein écran
    public TMP_Text digitText;            // centré
    public TMP_Text bottomText;           // bas écran

    // ---------------- Sprites ----------------
    [Header("Screens / Sprites")]
    public Sprite titleScreen;
    public Sprite instruction1;
    public Sprite instruction2;
    public Sprite instructionReal;

    public Sprite ready3;
    public Sprite ready2;
    public Sprite ready1;

    public Sprite maskWhite;
    public Sprite maskGreen;

    public Sprite mistakeWrongPress;
    public Sprite mistakeMissed;

    public Sprite wellDoneTraining;
    public Sprite wellDoneExperiment;

    // ---------------- Experiment settings ----------------
    [Header("Experiment Settings")]
    public string participantId = "P001";

    [Tooltip("Chiffre No-Go (ex: 3)")]
    public int noGoDigit = 3;

    [Tooltip("Durée d'affichage du chiffre (ms)")]
    public int digitDurationMs = 250;

    [Tooltip("Durée totale d'un essai chiffre+masque (ms)")]
    public int totalTrialTimeMs = 1150;

    [Tooltip("Bloc training: répétitions de 1..9 (2 => 18 essais)")]
    public int trainingRepetitions = 2;

    [Tooltip("Bloc test réel: répétitions de 1..9 (25 => 225 essais)")]
    public int realRepetitions = 25;

    // tailles 1..5
    private readonly Dictionary<int, float> sizeMap = new()
    {
        { 1, 40f },
        { 2, 60f },
        { 3, 80f },
        { 4, 100f },
        { 5, 120f }
    };

    // ---------------- State machine ----------------
    private enum SartState
    {
        TitleScreen,
        Instructions1,
        Instructions2,
        InstructionsReal,
        Countdown,
        Trial,
        Error,
        BlockFeedback,
        WellDoneTraining,
        WellDoneExperiment,
        End
    }

    private SartState state = SartState.TitleScreen;

    // ---------------- Trial vars ----------------
    private int blockNumber = 1;
    private Queue<int> digits = new();
    private int currentDigit;
    private int currentStimulusSize = 3;
    private int trialIndex = 0;

    private bool responded = false;
    private int? rtMs = null;
    private float trialStartRealtime = 0f;

    private Coroutine runningTrialCoroutine;
    private System.Random rng = new System.Random();

    // ---------------- Results ----------------
    [Serializable]
    private class SartResult
    {
        public string participantId;
        public string blockname;       // training / realtest
        public int blocknumber;
        public int trialType;          // 0=no-go,1=go
        public int digit;
        public int stimulusSize;       // 1..5
        public int responseOutcome;    // 1 correct, 0 erreur
        public int? rt_ms;
    }

    private readonly List<SartResult> allResults = new();

    // ---------------- Input fallback (Quest / Android IME) ----------------
    // Sur Quest, un clavier Bluetooth peut passer par l'IME Android et ne pas remonter
    // via Keyboard.current.spaceKey. Ce flag capte la barre espace via Event (OnGUI).
    private bool guiSpaceDown = false;

    private void OnGUI()
    {
        var e = Event.current;
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Space)
        {
            guiSpaceDown = true;
        }
    }

    // ---------------- Unity ----------------
    private void Start()
    {
        ApplyCanvasDefaults();
        ShowTitleScreen();
        Debug.Log("SART Start()");
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool anyKey =
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
#else
        bool anyKey = Input.anyKeyDown;
#endif

        // Navigation : title / instructions / feedback -> n'importe quelle touche
        if (state != SartState.Trial)
        {
            if (anyKey)
                HandleAdvanceOrResponse();

            return;
        }

        // En Trial -> réponse attendue (Space / A)
        if (WasResponsePressedThisFrame())
            HandleAdvanceOrResponse();
    }

    private void ApplyCanvasDefaults()
    {
        if (bitmapImage != null)
        {
            bitmapImage.preserveAspect = true;
            bitmapImage.sprite = null;
            bitmapImage.color = Color.white;
        }

        if (digitText != null)
        {
            digitText.text = "";
            digitText.fontSize = sizeMap[3];
            digitText.alignment = TextAlignmentOptions.Center;
        }

        if (bottomText != null)
        {
            bottomText.text = "";
            bottomText.alignment = TextAlignmentOptions.Center;
        }
    }

    // ---------------- Input helper ----------------
    private bool WasResponsePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        bool kb = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool gp = Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
#else
        bool kb = Input.GetKeyDown(KeyCode.Space);
        bool gp = Input.GetKeyDown(KeyCode.JoystickButton0);
#endif

        // Fallback Android/Quest: Event (OnGUI)
        bool gui = guiSpaceDown;
        guiSpaceDown = false;

#if ENABLE_INPUT_SYSTEM
        return kb || gp || gui;
#else
        return kb || gp || gui;
#endif
    }

    private void HandleAdvanceOrResponse()
    {
        switch (state)
        {
            case SartState.TitleScreen:
                ShowInstruction1();
                break;

            case SartState.Instructions1:
                ShowInstruction2();
                break;

            case SartState.Instructions2:
                StartCountdown(() => StartBlock(1, trainingRepetitions));
                break;

            case SartState.WellDoneTraining:
                ShowInstructionReal();
                break;

            case SartState.InstructionsReal:
                StartCountdown(() => StartBlock(2, realRepetitions));
                break;

            case SartState.Trial:
                RegisterResponseIfAllowed();
                break;

            case SartState.BlockFeedback:
                if (blockNumber == 1) ShowWellDoneTraining();
                else ShowWellDoneExperiment();
                break;

            case SartState.WellDoneExperiment:
                EndExperiment();
                break;

            // pendant Countdown / Error / End : on ignore
        }
    }

    // ---------------- Screen helpers ----------------
    private void ShowBitmap(Sprite s)
    {
        if (bitmapImage == null) return;
        bitmapImage.sprite = s;
        bitmapImage.enabled = (s != null);
    }

    private void ShowDigit(string s)
    {
        if (digitText == null) return;
        digitText.text = s ?? "";
    }

    private void ShowText(string s)
    {
        if (bottomText == null) return;
        bottomText.text = s ?? "";
    }

    private void ClearScreen()
    {
        ShowBitmap(null);
        ShowDigit("");
        ShowText("");
    }

    // ---------------- Fixed screens ----------------
    private void ShowTitleScreen()
    {
        state = SartState.TitleScreen;
        ShowBitmap(titleScreen);
        ShowDigit("");
        ShowText("");
    }

    private void ShowInstruction1()
    {
        state = SartState.Instructions1;
        ShowBitmap(instruction1);
        ShowDigit("");
        ShowText("");
    }

    private void ShowInstruction2()
    {
        state = SartState.Instructions2;
        ShowBitmap(instruction2);
        ShowDigit("");
        ShowText("");
    }

    private void ShowInstructionReal()
    {
        state = SartState.InstructionsReal;
        ShowBitmap(instructionReal);
        ShowDigit("");
        ShowText("");
    }

    private void ShowWellDoneTraining()
    {
        state = SartState.WellDoneTraining;
        ShowBitmap(wellDoneTraining);
        ShowDigit("");
        ShowText("");
    }

    private void ShowWellDoneExperiment()
    {
        state = SartState.WellDoneExperiment;
        ShowBitmap(wellDoneExperiment);
        ShowDigit("");
        ShowText("");
    }

    // ---------------- Countdown ----------------
    private void StartCountdown(Action nextBlockCallback)
    {
        if (runningTrialCoroutine != null)
        {
            StopCoroutine(runningTrialCoroutine);
            runningTrialCoroutine = null;
        }

        state = SartState.Countdown;
        StartCoroutine(CountdownRoutine(nextBlockCallback));
    }

    private IEnumerator CountdownRoutine(Action nextBlockCallback)
    {
        ShowBitmap(ready3); ShowDigit(""); ShowText("");
        yield return new WaitForSecondsRealtime(1f);

        ShowBitmap(ready2); ShowDigit(""); ShowText("");
        yield return new WaitForSecondsRealtime(1f);

        ShowBitmap(ready1); ShowDigit(""); ShowText("");
        yield return new WaitForSecondsRealtime(1f);

        ClearScreen();
        yield return new WaitForSecondsRealtime(0.5f);

        nextBlockCallback?.Invoke();
    }

    // ---------------- Block / trials ----------------
    private void StartBlock(int blockNum, int repetitions)
    {
        blockNumber = blockNum;
        digits = MakeDigitSequence(repetitions);
        trialIndex = 0;

        NextTrial();
    }

    private Queue<int> MakeDigitSequence(int repetitions)
    {
        var baseDigits = new List<int>();
        for (int d = 1; d <= 9; d++) baseDigits.Add(d);

        var seq = new List<int>(9 * repetitions);
        for (int i = 0; i < repetitions; i++) seq.AddRange(baseDigits);

        Shuffle(seq);
        return new Queue<int>(seq);
    }

    private void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void NextTrial()
    {
        if (runningTrialCoroutine != null)
        {
            StopCoroutine(runningTrialCoroutine);
            runningTrialCoroutine = null;
        }

        if (digits.Count == 0)
        {
            ShowBlockFeedback(blockNumber);
            return;
        }

        state = SartState.Trial;
        responded = false;
        rtMs = null;

        currentDigit = digits.Dequeue();
        trialIndex++;

        // stimulus size 1..5
        currentStimulusSize = rng.Next(1, 6);
        if (digitText != null) digitText.fontSize = sizeMap[currentStimulusSize];

        runningTrialCoroutine = StartCoroutine(TrialRoutine());
    }

    private IEnumerator TrialRoutine()
    {
        // phase chiffre
        ShowBitmap(null);
        ShowDigit(currentDigit.ToString(CultureInfo.InvariantCulture));
        ShowText("");

        trialStartRealtime = Time.realtimeSinceStartup;

        // attendre 250ms
        yield return new WaitForSecondsRealtime(digitDurationMs / 1000f);

        if (state != SartState.Trial) yield break;

        // phase masque
        if (responded && currentDigit != noGoDigit)
            ShowBitmap(maskGreen);
        else
            ShowBitmap(maskWhite);

        ShowDigit("");

        // attendre jusqu’à TOTAL_TRIAL_TIME
        float remaining = (totalTrialTimeMs - digitDurationMs) / 1000f;
        if (remaining > 0f)
            yield return new WaitForSecondsRealtime(remaining);

        if (state == SartState.Trial)
        {
            EndTrial();
        }
    }

    private void RegisterResponseIfAllowed()
    {
        if (state != SartState.Trial) return;
        if (responded) return;

        responded = true;
        float now = Time.realtimeSinceStartup;
        rtMs = Mathf.RoundToInt((now - trialStartRealtime) * 1000f);

        // feedback vert immédiat uniquement si GO (digit != 3)
        if (currentDigit != noGoDigit)
        {
            ShowBitmap(maskGreen);
            ShowDigit("");
        }
        // si digit == 3 : ne rien changer ici
    }

    private void EndTrial()
    {
        int trialType = (currentDigit == noGoDigit) ? 0 : 1; // 0=no-go,1=go
        int status = 1; // 1 correct, 0 erreur
        string errorType = null; // "commission" / "omission"

        if (currentDigit == noGoDigit && responded)
        {
            status = 0;
            errorType = "commission";
        }
        else if (currentDigit != noGoDigit && !responded)
        {
            status = 0;
            errorType = "omission";
        }

        string blockname = (blockNumber == 1) ? "training" : "realtest";

        allResults.Add(new SartResult
        {
            participantId = participantId,
            blockname = blockname,
            blocknumber = blockNumber,
            trialType = trialType,
            digit = currentDigit,
            stimulusSize = currentStimulusSize,
            responseOutcome = status,
            rt_ms = rtMs
        });

        if (errorType != null)
        {
            state = SartState.Error;
            ShowBitmap(errorType == "commission" ? mistakeWrongPress : mistakeMissed);
            ShowDigit("");
            ShowText("");

            StartCoroutine(ErrorPauseThenNext());
        }
        else
        {
            ClearScreen();
            StartCoroutine(ShortPauseThenNext(0.2f));
        }
    }

    private IEnumerator ErrorPauseThenNext()
    {
        yield return new WaitForSecondsRealtime(3f);
        ClearScreen();
        yield return new WaitForSecondsRealtime(0.5f);
        NextTrial();
    }

    private IEnumerator ShortPauseThenNext(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        NextTrial();
    }

    // ---------------- Block feedback ----------------
    private void ShowBlockFeedback(int blockNum)
    {
        state = SartState.BlockFeedback;

        var blockRes = allResults.FindAll(r => r.blocknumber == blockNum);

        int totalGo = blockRes.FindAll(r => r.trialType == 1).Count;
        int goMistakes = blockRes.FindAll(r => r.trialType == 1 && r.responseOutcome == 0).Count;

        int totalNoGo = blockRes.FindAll(r => r.trialType == 0).Count;
        int noGoMistakes = blockRes.FindAll(r => r.trialType == 0 && r.responseOutcome == 0).Count;

        string goMistakesP = totalGo > 0 ? (goMistakes / (double)totalGo * 100.0).ToString("0.0", CultureInfo.InvariantCulture) : "0.0";
        string noGoMistakesP = totalNoGo > 0 ? (noGoMistakes / (double)totalNoGo * 100.0).ToString("0.0", CultureInfo.InvariantCulture) : "0.0";

        string title = (blockNum == 1) ? "Résultats du bloc d'entraînement" : "Résultats du bloc test réel";

        string txt =
            title + "\n\n" +
            $"Nombre Go essais: {totalGo}\n" +
            $"Nombre Go erreurs: {goMistakes}\n" +
            $"Go erreurs: {goMistakesP}%\n\n" +
            $"Nombre NoGo essais: {totalNoGo}\n" +
            $"Nombre NoGo erreurs: {noGoMistakes}\n" +
            $"NoGo erreurs: {noGoMistakesP}%\n\n" +
            "Appuyez sur ESPACE (ou A) pour continuer";

        // pas de bitmap, juste texte
        ShowBitmap(null);
        ShowDigit("");
        ShowText(txt);
    }

    // ---------------- Export CSV ----------------
    private void EndExperiment()
    {
        state = SartState.End;

        ClearScreen();

        string path = SaveCsv();
        ShowText("Fin de l'expérience.\n\nMerci d'avoir participé!\n\n" +
                 "Fichier CSV sauvegardé ici :\n" + path);
    }

    private string SaveCsv()
    {
        if (allResults.Count == 0)
            return "(aucun résultat)";

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string filename = $"sart_results_{participantId}_{stamp}.csv";

        string folder = Application.persistentDataPath;
        string fullPath = Path.Combine(folder, filename);

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",",
            "participant_id",
            "nom du bloc",
            "n° du bloc",
            "go_nogo",
            "numéro",
            "taille du stimulus",
            "responseOutcome",
            "tpsreac_ms"
        ));

        foreach (var r in allResults)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(r.participantId),
                EscapeCsv(r.blockname),
                r.blocknumber.ToString(CultureInfo.InvariantCulture),
                r.trialType.ToString(CultureInfo.InvariantCulture),
                r.digit.ToString(CultureInfo.InvariantCulture),
                r.stimulusSize.ToString(CultureInfo.InvariantCulture),
                r.responseOutcome.ToString(CultureInfo.InvariantCulture),
                r.rt_ms?.ToString(CultureInfo.InvariantCulture) ?? ""
            ));
        }

        File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);

        // utile en debug via logcat / Unity console
        Debug.Log($"[SART] CSV saved: {fullPath}");

        return fullPath;
    }

    private static string EscapeCsv(string s)
    {
        if (s == null) return "";
        // Ici on évite la virgule/retour ligne en mettant entre guillemets si nécessaire
        bool mustQuote = s.Contains(",") || s.Contains("\n") || s.Contains("\r") || s.Contains("\"");
        if (!mustQuote) return s;

        string escaped = s.Replace("\"", "\"\"");
        return "\"" + escaped + "\"";
    }
}
