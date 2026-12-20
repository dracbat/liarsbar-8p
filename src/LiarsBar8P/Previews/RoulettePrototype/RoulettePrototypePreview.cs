namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: a look at the developers' early, unused revolver table, its characters and their
/// animations, on the main menu with nothing of it on the network. Not Liar's Roulette, and no
/// practice of it (the owner removed that). The recipe and its checks:
/// tools/isil_out/ov/v330/town/assess_town-other.json and check_town-other.json. This stub never
/// opens; its builder replaces this folder and nothing else (<see cref="IPreview"/> is the contract).
/// </summary>
internal sealed class RoulettePrototypePreview : IPreview
{
    public string Id => "rouletteproto";
    public string Title => "THE OLD REVOLVER TABLE";
    public string Blurb => "The developers' early, unused revolver table: its characters and their animations.";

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
