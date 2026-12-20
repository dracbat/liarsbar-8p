namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: the preview of the developers' unannounced slot machine, its rules, reels and
/// lit sign played for nothing: no money of any kind, no bet, no winnings (the owner's decision).
/// The recipe and its checks: tools/isil_out/ov/v330/town/assess_darts-slots.json and
/// check_darts-slots.json. This stub never opens; its builder replaces this folder and nothing
/// else (<see cref="IPreview"/> is the contract).
/// </summary>
internal sealed class LuckPreview : IPreview
{
    public string Id => "luck";
    public string Title => "THE SLOT MACHINE";
    public string Blurb => "The developers' unannounced slot machine, from the game's own rules. Played for nothing: no bet, no winnings.";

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
