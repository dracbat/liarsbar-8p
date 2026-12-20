namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: a walk around one of the game's bars, loaded offline with no table, moving with
/// the movement code of the developers' unreleased content, with the bars' own switched-off
/// seasonal decorations shown there (the owner's decision: only inside this walk). A FULLY LOADED
/// extra, never the developers' feature. The recipe and its checks: tools/isil_out/ov/v330/town/
/// assess_town-other.json and check_town-other.json. This stub never opens; its builder replaces
/// this folder and nothing else (<see cref="IPreview"/> is the contract: the bars it loads go in
/// <see cref="IPreview.Scenes"/>, and its Close takes the game back to the main menu).
/// </summary>
internal sealed class BarWalkPreview : IPreview
{
    public string Id => "barwalk";
    public string Title => "WALK THE BARS";
    public string Blurb => "Walk around the game's bars, moving the way the developers' unreleased content moves. A FULLY LOADED extra, not their feature.";

    public bool Available(out string why)
    {
        why = "not built yet";
        return false;
    }

    public void Open(PreviewWindow window) { }
    public void Close() { }
    public void Frame() { }
    public void Late() { }
}
