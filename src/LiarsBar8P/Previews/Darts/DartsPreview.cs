namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: the preview of the developers' unannounced darts, thrown with the game's own
/// code at a board the mod draws, on the main menu. The recipe and its checks:
/// tools/isil_out/ov/v330/town/assess_darts-slots.json and check_darts-slots.json. This stub
/// never opens; its builder replaces this folder and nothing else (<see cref="IPreview"/> is the
/// contract: the pointer through <see cref="PreviewWindow.LockCursor"/>, its throw patch through
/// <see cref="IPreview.Patches"/>).
/// </summary>
internal sealed class DartsPreview : IPreview
{
    public string Id => "darts";
    public string Title => "DARTS";
    public string Blurb => "The developers' unannounced darts, from the game's own code, on a board drawn by FULLY LOADED.";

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
