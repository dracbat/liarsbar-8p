using System;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiarsBar8P;

/// <summary>
/// COPY INVITE, beside the lobby's ID in the bar along the bottom of every lobby of a modded table.
///
/// Most tables start with a friend joining a friend, and the ID alone does not tell the friend
/// which mod, which version, or where to get it. One click puts all of that on the clipboard, in
/// the player's language, ready to paste into a chat: the mod's name and version, JOIN WITH ID
/// and the number, and the page the mod comes from (its Nexus Mods page in that build). The
/// control is the game's own copy icon, cloned, with a label in the bar's own type, and it says
/// "(Copied)" for a moment the way the ID's copy does (<see cref="LobbyId"/>).
///
/// Only at a modded table, never near ranked, and only on a player's click: the developer drive
/// writes the same words to a file instead (<see cref="CopyForTest"/>). The text is never logged.
/// </summary>
internal static class CopyInvite
{
    // Every word a player sees from this class. {0} the mod's full name, {1} its version, {2} the lobby's ID, {3} the page.
    private const string Label = "COPY INVITE";
    private const string Copied = "(Copied)";
    private const string InviteWords = "{0} v{1} table - JOIN WITH ID {2} - get the mod: {3}";

    private const string IconSprite = "icon_copy";
    private const string Name = "LB8P_CopyInvite";
    private const float Gap = 18f;
    private const float CopiedSeconds = 2f;

    private static GameObject _root;
    private static TextMeshProUGUI _label, _hint;
    private static IntPtr _bar;
    private static float _copiedUntil;
    private static int _wordsFor = -1;

    /// <summary>From <see cref="ModTicker"/>. Builds the control in a modded table's lobby and keeps it right.</summary>
    internal static void Tick()
    {
        var room = LobbyController.Instance;
        ulong id = room != null ? room.CurrentLobbyID : 0;
        bool show = room != null && Table.Modded && !RankedGuard.Near && LobbyId.IsLobby(id);

        var label = show ? room.LoobyIdText : null;
        var bar = label != null ? label.transform.parent : null;
        if (bar == null || !bar.gameObject.activeInHierarchy)
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
            return;
        }

        if (_root == null || _bar != bar.Pointer) Build(bar, label);
        if (_root == null) return;
        if (!_root.activeSelf) _root.SetActive(true);

        if (_wordsFor != Words.Generation)
        {
            _wordsFor = Words.Generation;
            _label.text = Words.T(Label);
        }

        if (_copiedUntil > 0f && Time.unscaledTime >= _copiedUntil)
        {
            _copiedUntil = 0f;
            _hint.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// The control: the game's copy icon, cloned, with the words after it, in a clear box that takes
    /// the click, laid just right of the area the ID's own copy takes clicks in.
    /// </summary>
    private static void Build(Transform bar, TMP_Text like)
    {
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null;
        _bar = bar.Pointer;

        Transform icon = null;
        RectTransform hit = null;
        TMP_Text hintLike = null;
        for (int i = 0; i < bar.childCount; i++)
        {
            var child = bar.GetChild(i);
            var image = child.GetComponent<Image>();
            if (icon == null && image != null && image.sprite != null && image.sprite.name == IconSprite) icon = child;
            if (hit == null && child.GetComponent<EventTrigger>() != null) hit = child.GetComponent<RectTransform>();
            var text = child.GetComponent<TextMeshProUGUI>();
            if (hintLike == null && text != null && !child.gameObject.activeSelf) hintLike = text;
        }
        if (icon == null || hit == null)
        {
            Plugin.Log.LogWarning("[invite] the lobby's copy icon was not found - no COPY INVITE in this lobby");
            return;
        }

        var root = new GameObject(Name) { layer = bar.gameObject.layer };
        var box = root.AddComponent<RectTransform>();
        box.SetParent(bar, false);
        box.anchorMin = hit.anchorMin;
        box.anchorMax = hit.anchorMax;
        box.pivot = new Vector2(0f, hit.pivot.y);
        box.anchoredPosition = new Vector2(hit.anchoredPosition.x + hit.sizeDelta.x * (1f - hit.pivot.x) + Gap, hit.anchoredPosition.y);

        var clear = root.AddComponent<Image>();
        clear.color = new Color(0f, 0f, 0f, 0f);
        clear.raycastTarget = true;

        var button = root.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        var nav = button.navigation;
        nav.mode = Navigation.Mode.None;   // a controller's moves stay with the game's own buttons
        button.navigation = nav;
        button.onClick.AddListener(new Action(Clicked));

        var iconCopy = UnityEngine.Object.Instantiate(icon.gameObject, box);
        iconCopy.name = "Icon";
        var iconBox = iconCopy.GetComponent<RectTransform>();
        iconBox.anchorMin = iconBox.anchorMax = iconBox.pivot = new Vector2(0f, 0.5f);
        iconBox.anchoredPosition = Vector2.zero;
        var iconImage = iconCopy.GetComponent<Image>();
        if (iconImage != null) iconImage.raycastTarget = false;
        float iconWidth = iconBox.sizeDelta.x;

        _label = Text(box, "Label", like, like.fontSize * 0.8f, new Vector2(0f, 0.5f));
        _label.rectTransform.anchoredPosition = new Vector2(iconWidth + 8f, 0f);
        _label.text = Words.T(Label);
        _label.color = ModCanvas.Gold;   // the gold of LOBBY ID beside it, which its text colour alone does not carry
        _wordsFor = Words.Generation;

        float width = iconWidth + 8f + _label.GetPreferredValues(_label.text).x + 4f;
        box.sizeDelta = new Vector2(width, hit.sizeDelta.y);
        _label.rectTransform.sizeDelta = new Vector2(width - iconWidth - 8f, hit.sizeDelta.y);

        // The acknowledgement, over the words, in the type of the ID's own hint.
        _hint = Text(box, "Copied", hintLike ?? like, hintLike != null ? hintLike.fontSize : like.fontSize * 0.5f, new Vector2(0f, 1f));
        _hint.rectTransform.pivot = new Vector2(0f, 0f);
        _hint.rectTransform.anchoredPosition = new Vector2(iconWidth + 8f, 0f);
        _hint.rectTransform.sizeDelta = new Vector2(width, 20f);
        _hint.gameObject.SetActive(false);

        _root = root;
        Plugin.Log.LogInfo("[invite] COPY INVITE is in the lobby's bar");
    }

    private static TextMeshProUGUI Text(RectTransform parent, string name, TMP_Text like, float size, Vector2 anchor)
    {
        var go = new GameObject(name) { layer = parent.gameObject.layer };
        var box = go.AddComponent<RectTransform>();
        box.SetParent(parent, false);
        box.anchorMin = box.anchorMax = anchor;
        box.pivot = new Vector2(0f, 0.5f);

        var text = go.AddComponent<TextMeshProUGUI>();
        text.font = like.font;
        text.fontSize = size;
        text.color = like.color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        text.richText = false;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>The words, for this lobby, in the player's language.</summary>
    private static string Invite(ulong id) =>
        Words.F(InviteWords, Plugin.FullName, Plugin.Version, id.ToString(CultureInfo.InvariantCulture), Plugin.Page);

    /// <summary>A player's click: the words go on the clipboard.</summary>
    private static void Clicked()
    {
        try
        {
            var room = LobbyController.Instance;
            ulong id = room != null ? room.CurrentLobbyID : 0;
            if (!LobbyId.IsLobby(id) || !Table.Modded || RankedGuard.Near) return;

            GUIUtility.systemCopyBuffer = Invite(id);
            Acknowledge();
            Plugin.Log.LogInfo("[invite] the invite is on the clipboard");
        }
        catch (Exception e) { Plugin.Log.LogWarning($"[invite] could not copy the invite: {e.Message}"); }
    }

    /// <summary>
    /// Developer drive only: the words the click would copy, written to <c>invite-copy.txt</c>
    /// under local app data instead, so a test never touches the clipboard of the PC it runs on.
    /// </summary>
    internal static string CopyForTest()
    {
        var room = LobbyController.Instance;
        ulong id = room != null ? room.CurrentLobbyID : 0;
        if (!Dev.Enabled || !LobbyId.IsLobby(id)) return "no lobby to invite to";

        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiarsBar8P", "invite-copy.txt");
        File.WriteAllText(path, Invite(id));
        Acknowledge();
        return "written to invite-copy.txt" + (_root != null && _root.activeInHierarchy ? ", the control is showing" : ", the control is not showing");
    }

    private static void Acknowledge()
    {
        if (_hint == null) return;
        _hint.text = Words.T(Copied);
        _hint.gameObject.SetActive(true);
        _copiedUntil = Time.unscaledTime + CopiedSeconds;
    }
}
