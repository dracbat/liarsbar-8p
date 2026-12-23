using System;
using Mirror;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The poses a bot's seat would be given by its owner's machine, given by the host instead.
///
/// A seated player's own copy of the game sets a few of their animator's values each frame from
/// what the server has told everyone: shown at the reveal, out of the match, won it, holding cards,
/// taking aim. The seat's network animator then carries those values to every other machine. A
/// bot's seat has no owner, so nobody sets them; but with no owner the server's animator is the one
/// that is carried, so setting them here on the host shows them on every screen.
///
/// Only values the server has already made public go in, which is all the owner's copy uses for
/// them, and one the brain chooses: whether a bot in Liar's Deck or the Chaos deck has its cards
/// raised, as a person holds the look key while choosing what to throw. A bot never looks under its
/// cup in Liar's Dice, because it has nobody to show its dice to; what the host draws of them is
/// <see cref="HiddenDice"/>'s.
///
/// At Liar's Poker the owner's copy also has a part in the fold: it loads the gun the seat then
/// fires (<see cref="LoadGun"/>).
///
/// Also, once per seat, the animator is told to run whether or not the host's camera can see the
/// seat: a seat behind the host still has to finish an animation the game waits for, a throw's
/// among them. At Liar's Poker and Liar's Slots every animator of the seat is, its machine's reels
/// and its cards included: the end of a Slots spin and its dead spin are moments of animations the
/// game waits for. At Liar's Slots every copy sets each seat's poses itself from what the server
/// has made public, a bot's seat included, so nothing more is needed there.
/// </summary>
internal static class BotPuppet
{
    // The animator values the owner's copy sets, as the game spells them.
    private const string Shown = "Show";
    private const string Out = "Dead";
    private const string Won = "Winner";
    private const string Holding = "HaveCard";
    private const string Raised = "Look";
    private const string Aiming = "TakeAim";

    /// <summary>From <see cref="ModTicker"/>, on the host.</summary>
    internal static void Tick()
    {
        if (!BotSeats.Any || !NetworkServer.active) return;

        foreach (var seat in BotSeats.Seated())
        {
            try
            {
                var body = seat.Body;
                var anim = body != null ? body.animator : null;
                if (anim == null) continue;

                if (!seat.Animating)
                {
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    seat.Animating = true;
                }
                if ((seat.Texas != null || seat.Spin != null) && Time.time - seat.AnimatorsAt >= PartsEvery)
                    AllParts(seat, body);

                if (seat.Dice != null) Dice(anim, seat.Player);
                else if (seat.Deck != null) Deck(anim, seat);
                else if (seat.Chaos != null) Chaos(anim, seat);
                else if (seat.Texas != null) Texas(anim, seat);

                if (seat.Player.Winner && !seat.Won)
                {
                    seat.Won = true;
                    Plugin.Log.LogInfo($"[bot] the match is won by a bot, at seat {seat.Player.Slot}");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[bot] seat {SlotOf(seat)}'s pose: {e.Message}");
            }
        }
    }

    /// <summary>How often a Liar's Poker or Liar's Slots seat's animators are looked for again.</summary>
    private const float PartsEvery = 2f;

    /// <summary>
    /// Every animator of a Liar's Poker or Liar's Slots seat runs unseen: its cards, its machine and
    /// its reels. Without it a bot's slot machine out of the host's sight never finished its spin,
    /// whose end the game waits for.
    /// </summary>
    private static void AllParts(BotSeats.Seat seat, CharController body)
    {
        seat.AnimatorsAt = Time.time;
        int n = 0;
        foreach (var part in body.GetComponentsInChildren<Animator>(true))
        {
            if (part == null) continue;
            n++;
            if (part.cullingMode != AnimatorCullingMode.AlwaysAnimate) part.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        var machine = seat.Spin != null ? seat.Spin.slotMachine : null;
        if (machine != null && !machine.transform.IsChildOf(body.transform))
            foreach (var part in machine.GetComponentsInChildren<Animator>(true))
            {
                if (part == null) continue;
                n++;
                if (part.cullingMode != AnimatorCullingMode.AlwaysAnimate) part.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        if (n != seat.Animators)
        {
            Dev.Log("bot", $"seat {SlotOf(seat)}: {n} animator(s) run unseen (were {seat.Animators}){SpinEvents(seat, body)}");
            seat.Animators = n;
        }
    }

    /// <summary>For the developer's log: where the animation events of a Slots seat's spin sit, and whether they run unseen.</summary>
    private static string SpinEvents(BotSeats.Seat seat, CharController body)
    {
        if (seat.Spin == null || !Dev.Enabled) return "";
        try
        {
            int mine = 0, under = 0, awake = 0;
            foreach (var e in UnityEngine.Object.FindObjectsOfType<SpinAnimEvent>())
            {
                if (e == null || e._spinGamePlay == null || e._spinGamePlay.Pointer != seat.Spin.Pointer) continue;
                mine++;
                if (e.transform.IsChildOf(body.transform)) under++;
                var a = e.GetComponent<Animator>();
                if (a != null && a.cullingMode == AnimatorCullingMode.AlwaysAnimate) awake++;
            }
            return $"; its spin's events: {mine}, {under} under the seat, {awake} running unseen";
        }
        catch (Exception e) { return $"; its spin's events: {e.Message}"; }
    }

    /// <summary>What the owner's copy of a dice seat sets: the pose at the reveal, out, and the win.</summary>
    private static void Dice(Animator anim, PlayerStats p)
    {
        anim.SetBool(Out, p.Dead);
        if (p.Winner)
        {
            anim.SetBool(Won, true);
            anim.SetBool(Shown, false);
        }
        else if (!p.Dead)
            anim.SetBool(Shown, p.Show);
    }

    /// <summary>
    /// What the owner's copy of a Liar's Deck seat sets: its cards held while it has any, and raised
    /// while the bot chooses. Only the pose: the seat's own flag for looking is read nowhere but on
    /// its owner's copy, so it stays as it is. The game sets the win and the death on every machine
    /// itself.
    /// </summary>
    private static void Deck(Animator anim, BotSeats.Seat seat)
    {
        bool dead = seat.Player.Dead;
        anim.SetBool(Holding, seat.Deck.haveCards && !dead);
        anim.SetBool(Raised, seat.Looking && !dead);
    }

    /// <summary>
    /// What the owner's copy of a Liar's Poker seat sets: its cards held while it has any, until it
    /// is out or has won, the win, and its gun loaded for a fold. The game's own values for the
    /// poses, so they are the ones that seat's animator has.
    /// </summary>
    private static void Texas(Animator anim, BotSeats.Seat seat)
    {
        var p = seat.Player;
        if (p.Winner) anim.SetBool(TexasGamePlay.Winner, true);
        else if (!p.Dead) anim.SetBool(TexasGamePlay.HaveCard, seat.Texas.HaveCards);
        LoadGun(anim, seat.Texas);
    }

    /// <summary>
    /// The test driver's "botload off": no bot's gun is loaded for it, so a bot that folds freezes the
    /// way it did before <see cref="LoadGun"/>, and a test can show that it would see that.
    /// </summary>
    internal static bool TestNoLoad { get; set; }

    /// <summary>
    /// A seat that folds at Liar's Poker takes up its gun, puts in its bullets one at a time and
    /// pulls the trigger. The server settles the fold by itself, but only the owner's copy counts
    /// the bullets in and then says the gun is loaded, and the seat's animation goes no further
    /// until it does. A bot that folded said its line and then sat still with its gun half loaded
    /// for the rest of the match, on every screen. So the host starts the game's own count for it,
    /// as the owner's copy would: when the seat reaches the first bullet, and once at a time.
    /// </summary>
    private static void LoadGun(Animator anim, TexasGamePlay gp)
    {
        if (TestNoLoad && Fair.TestsAllowed) return;
        if (gp.waitingforbul) return;

        // A fold leaves its last count in the animator. With that, the next fold runs past the first bullet within a frame, too
        // short to be seen from here, and freezes at the second. So the count is back at nothing whenever no gun is being loaded.
        anim.SetFloat(TexasGamePlay.Put, 0f);
        if (anim.GetCurrentAnimatorStateInfo(0).shortNameHash != AnimHash.State.PutBullet1) return;

        gp.bulletput = 0f;
        gp.putt = 0;
        gp.waitingforbul = true;
        gp.StartCoroutine(gp.waitforPutBullet());
    }

    /// <summary>How long after its shot a seat's own copy takes its gun down, as the shot's picture ends.</summary>
    private const float GunDownAfter = 2f;

    /// <summary>
    /// The Chaos deck's: the same, and the aiming pose while it holds the gun. Its death is told to
    /// one machine only, the shooter's, so it is set here as well for every screen. Once its shot
    /// has gone, its gun is taken down the server's way, which tells every machine.
    /// </summary>
    private static void Chaos(Animator anim, BotSeats.Seat seat)
    {
        var gp = seat.Chaos;
        var p = seat.Player;
        if (seat.FiredAt >= 0f && Time.time - seat.FiredAt >= GunDownAfter)
        {
            seat.FiredAt = -1f;
            if (gp.TakingAim)
            {
                gp.ClearAimStateAfterFire();
                if (gp.TakingAim) gp.NetworkTakingAim = false;
                Dev.Log("bot", $"seat {p.Slot}'s gun put away after its shot, as its own copy would");
            }
        }
        bool aiming = gp.TakingAim && !p.Dead;
        anim.SetBool(Out, p.Dead);
        anim.SetBool(Holding, gp.HaveCards && !p.Dead);
        anim.SetBool(Aiming, aiming);
        anim.SetBool(Raised, seat.Looking && !p.Dead && !aiming);
    }

    private static int SlotOf(BotSeats.Seat seat)
    {
        try { return seat.Player != null ? seat.Player.Slot : -1; }
        catch { return -1; }
    }
}
