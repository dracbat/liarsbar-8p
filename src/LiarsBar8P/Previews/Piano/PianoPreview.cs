namespace LiarsBar8P;

/// <summary>
/// NOT BUILT YET: the preview of the developers' unreleased piano, its play-along songs and its
/// free play, on its own screens and synthesized sound, with no seat, no coins and nobody
/// listening. The recipe and its checks: tools/isil_out/ov/v330/town/assess_piano.json and
/// check_piano.json. This stub never opens; its builder replaces this folder and nothing else
/// (<see cref="IPreview"/> is the contract: its settings writes go through
/// <see cref="IPreview.PrefsPrefixes"/>, its music through <see cref="PreviewWindow.HushMenuMusic"/>).
/// </summary>
internal sealed class PianoPreview : IPreview
{
    public string Id => "piano";
    public string Title => "THE PIANO";
    public string Blurb => "The developers' unreleased piano, from the game's own code: play along to songs, or play freely.";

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
