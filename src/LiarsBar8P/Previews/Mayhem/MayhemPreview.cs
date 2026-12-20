namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: the preview of the developers' unreleased arcade minigame of shooting bugs in a
/// field of mushrooms, run from the game's own engine-free code in a picture of its own
/// (<see cref="PreviewWindow.Picture"/>). The recipe and its checks: tools/isil_out/ov/v330/town/
/// assess_mayhem.json and check_mayhem.json. This stub never opens; its builder replaces this
/// folder and nothing else (<see cref="IPreview"/> is the contract).
/// </summary>
internal sealed class MayhemPreview : IPreview
{
    public string Id => "mayhem";
    public string Title => "THE ARCADE SHOOTER";
    public string Blurb => "The developers' unreleased arcade minigame, run from the game's own code.";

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
