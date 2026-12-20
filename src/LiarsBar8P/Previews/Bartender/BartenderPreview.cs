namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: the preview of the developers' unreleased arcade minigame of sliding drinks to
/// the bar's regulars, run from the game's own code with stand-in pictures drawn by the mod
/// (none of its art ships). The recipe and its checks: tools/isil_out/ov/v330/town/
/// assess_arcade.json and check_arcade.json. This stub never opens; its builder replaces this
/// folder and nothing else (<see cref="IPreview"/> is the contract).
/// </summary>
internal sealed class BartenderPreview : IPreview
{
    public string Id => "bartender";
    public string Title => "THE BARTENDER GAME";
    public string Blurb => "The developers' unreleased arcade minigame about serving drinks, from the game's own code. The pictures are stand-ins by FULLY LOADED.";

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
