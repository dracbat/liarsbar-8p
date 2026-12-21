using System;
using System.Collections.Generic;
using TMPro;
using Town.Piano;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// The developers' screens made true offline, and nothing else about them changed. In their game a
/// song costs coins and pays a prize by its grade, and free play is heard by the whole room; here
/// nothing costs or pays and nobody else hears. So their coin pictures (blank boxes here: the
/// picture is not on the menu) and every coin amount are switched off, and the lines about prizes
/// and the room say so instead (<see cref="PianoWords"/>). Everything else on their screens is their
/// own words, in their own English, as they left them.
///
/// Found once, when the screens are built: by the fields their code writes the amounts through,
/// and by their own words and names (their coin pictures are all called "Coin", or on the song
/// board's prize table "Coin" and the grade, "CoinS" to "CoinF"; their amounts
/// "Amount"). Their code writes some of these again every frame (the fee on PLAY, the prize on the
/// results), so <see cref="Apply"/> runs after their late frame, every frame. A word the developers
/// change is simply not found, and their own shows; <see cref="Describe"/> says what was found.
/// </summary>
internal sealed class PianoDress
{
    // Their words, exactly, that are not true here. The dots are the middle dots of their own lines.
    private const string Entry = "ENTRY";
    private const string WinUpTo = "WIN UP TO";
    private const string PrizeByGrade = "PRIZE BY GRADE";
    private const string RoomHearsCard = "FREE PLAY  \u00B7  THE ROOM HEARS YOU";
    private const string RoomHearsBar = "THE BAR PIANO  \u00B7  FREE  \u00B7  THE ROOM HEARS YOU";
    private const string GradePays = "FINISH THE SONG: YOUR GRADE PAYS";
    private const string StopPays = "STOPPING PAYS NO PRIZE";

    private sealed class Said
    {
        internal TMP_Text Text;
        internal string English;
        internal TMP_FontAsset Face;
    }

    private readonly List<Said> _said = new();
    private readonly List<TMP_Text> _quiet = new();
    private readonly List<Image> _hidden = new();
    private readonly HashSet<IntPtr> _seen = new();
    private int _wordsIn = -1;
    private int _coins, _amounts, _prizes, _room, _lines;

    /// <summary>One line for the log: how much was found.</summary>
    internal string Found =>
        $"dressed: {_coins} coin picture(s) and {_amounts} amount(s) off, {_prizes} coin or prize line(s) and {_room} room line(s) reworded, {_lines} prize note(s) off";

    /// <summary>What there is to dress on the developers' screens, found once they are built.</summary>
    internal static PianoDress Find(TownPianoUi ui, RectTransform root)
    {
        var dress = new PianoDress();

        foreach (var image in root.GetComponentsInChildren<Image>(true))
            if (image != null && IsCoin(image.name) && dress.Hide(image)) dress._coins++;

        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text == null) continue;
            if (text.name == "Amount")
            {
                if (dress.Quiet(text)) dress._amounts++;
                continue;
            }
            switch (text.text)
            {
                case Entry:
                    if (dress.Say(text, PianoWords.NoCoins)) dress._prizes++;
                    break;
                case WinUpTo:
                    if (dress.Say(text, PianoWords.NoPrizes)) dress._prizes++;
                    break;
                case PrizeByGrade:
                    if (dress.Say(text, PianoWords.NoPrizesHere)) dress._prizes++;
                    break;
                case RoomHearsCard:
                case RoomHearsBar:
                    if (dress.Say(text, PianoWords.OnlyYou)) dress._room++;
                    break;
                case GradePays:
                case StopPays:
                    if (dress.Quiet(text)) dress._lines++;
                    break;
            }
        }

        // What their code writes coins and prizes into, every frame it shows them.
        if (dress.Quiet(ui.playFee)) dress._amounts++;
        if (dress.Quiet(ui.prizeLine)) dress._lines++;
        if (dress.Quiet(ui.resPrize)) dress._amounts++;
        if (dress.Quiet(ui.topPrizeText)) dress._amounts++;
        var fees = ui.entryFeeTexts;
        if (fees != null)
            for (int i = 0; i < fees.Count; i++)
                if (dress.Quiet(fees[i])) dress._amounts++;
        foreach (var text in Each(ui.prizeAmounts))
            if (dress.Quiet(text)) dress._amounts++;
        foreach (var text in Each(ui.prizeGrades))
            if (dress.Quiet(text)) dress._lines++;
        if (dress.Hide(ui.playCoin)) dress._coins++;
        if (dress.Hide(ui.resCoin)) dress._coins++;
        if (dress.Say(ui.resPrizeLabel, PianoWords.NoPrizesHere)) dress._prizes++;

        dress.Apply();
        return dress;
    }

    private static IEnumerable<TMP_Text> Each(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<TMP_Text> texts)
    {
        if (texts == null) yield break;
        for (int i = 0; i < texts.Length; i++) yield return texts[i];
    }

    /// <summary>
    /// One of their coin pictures, by its name. The song board names its prize table's coins after
    /// their grades, so "Coin" alone missed those six: with no coin picture on the menu, each showed
    /// as a white box under NO PRIZES IN THIS PREVIEW.
    /// </summary>
    private static bool IsCoin(string name) => name != null && name.StartsWith("Coin", StringComparison.Ordinal);

    private bool First(Component part) => part != null && _seen.Add(part.Pointer);

    private bool Hide(Image image)
    {
        if (!First(image)) return false;
        _hidden.Add(image);
        return true;
    }

    private bool Quiet(TMP_Text text)
    {
        if (!First(text)) return false;
        _quiet.Add(text);
        return true;
    }

    /// <summary>Words of the mod's own in place of theirs, made smaller if a language's are longer than the space their words had.</summary>
    private bool Say(TMP_Text text, string english)
    {
        if (!First(text)) return false;
        float size = text.fontSize;
        text.enableWordWrapping = false;
        text.fontSizeMax = size;
        text.fontSizeMin = size * 0.5f;
        text.enableAutoSizing = true;
        text.richText = false;
        _said.Add(new Said { Text = text, English = english, Face = text.font });
        return true;
    }

    /// <summary>
    /// Every frame, after the developers' screens have had their late frame: their coins and
    /// amounts off, and the mod's words in place, in the game's language. In English their own face
    /// stays; in the others the mod's face for the language, which holds every letter of it.
    /// </summary>
    internal void Apply()
    {
        bool language = _wordsIn != Words.Generation;
        _wordsIn = Words.Generation;

        foreach (var said in _said)
        {
            var text = said.Text;
            if (text == null) continue;
            if (language)
            {
                var face = Words.Now == Tongue.En ? said.Face : ModCanvas.TextFace ?? said.Face;
                if (face != null && text.font != face) text.font = face;
            }
            string words = Words.T(said.English);
            if (text.text != words) text.text = words;
        }
        foreach (var text in _quiet)
            if (text != null && text.enabled) text.enabled = false;
        foreach (var image in _hidden)
            if (image != null && image.enabled) image.enabled = false;
    }

    /// <summary>For the test driver: what was found and what each shows now.</summary>
    internal string Describe()
    {
        int quiet = 0, hidden = 0;
        foreach (var text in _quiet) if (text != null && !text.enabled) quiet++;
        foreach (var image in _hidden) if (image != null && !image.enabled) hidden++;
        var words = new List<string>();
        foreach (var said in _said)
            if (said.Text != null) words.Add($"'{said.Text.text}'");
        return $"{Found}; now {hidden}/{_hidden.Count} picture(s) and {quiet}/{_quiet.Count} text(s) off; words shown: {string.Join(", ", words)}";
    }
}
