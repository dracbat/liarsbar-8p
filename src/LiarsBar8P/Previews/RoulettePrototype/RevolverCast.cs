using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LiarsBar8P;

/// <summary>
/// The old revolver table's three characters, found in the game's own files and copied with nothing
/// of the game's code left on them.
///
/// <b>Where they are.</b> Each is a whole networked player of that table (its player record, network
/// identity, network transforms and animators, voice, face, the table player's own component, the
/// gun's and the one that took the arm and the head off), and all three sit in the list of objects
/// the menu's network manager may spawn. Nothing spawns them: the table has no manager, no scene and
/// no game mode any more. They are looked up there by name, and only read.
///
/// <b>How a copy is made.</b> Under a switched-off holder, so none of its Awake or OnEnable can run
/// (Mirror's network identity included), and then every script on it is destroyed before it is ever
/// switched on, deepest first and each object's last first, so nothing that needs another goes after
/// it. What would draw on its own is switched off first: the 3D text over the player and the gun (a
/// name and two grey boxes), any sprite, every particle effect (the blood and the muzzle flash), and
/// the head camera, which would otherwise take the main menu's own camera over. Its sound sources
/// are switched off; the gun's own animator has no controller and is switched off too. What is left
/// is the character's meshes, its revolver and the one animator that plays the developers' animations.
/// None of this is sent anywhere or seen by Mirror: it is a picture, not a player.
/// </summary>
internal static class RevolverCast
{
    /// <summary>The three, by the developers' names for them, and the names the player knows them by.</summary>
    internal static readonly (string Prefab, string Label)[] Wanted =
    {
        ("Bristle_Roulette", RevolverWords.Bristle),
        ("Foxy_Roulette", RevolverWords.Foxy),
        ("Toar_Roulette", RevolverWords.Toar),
    };

    /// <summary>
    /// The three characters' originals, in <see cref="Wanted"/>'s order (null for one not found), and
    /// why none are, from the menu's network manager's list of objects it may spawn. Read, never
    /// changed. Null and a reason when the manager is not up or holds none of them.
    /// </summary>
    internal static GameObject[] Find(out string why)
    {
        why = null;
        var found = new GameObject[Wanted.Length];
        int count = 0;

        var manager = Mirror.NetworkManager.singleton;
        if (manager == null)
        {
            why = "the game's network manager is not up";
            return null;
        }
        var list = manager.spawnPrefabs;
        if (list != null)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var prefab = list[i];
                if (prefab == null) continue;
                int at = IndexOf(prefab.name);
                if (at < 0 || found[at] != null) continue;
                found[at] = prefab;
                count++;
            }
        }
        if (count > 0) return found;
        why = "none of the old revolver table's characters is in the game's files";
        return null;
    }

    private static int IndexOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return -1;
        for (int i = 0; i < Wanted.Length; i++)
            if (Wanted[i].Prefab == name) return i;
        return -1;
    }

    /// <summary>
    /// A script-free copy of <paramref name="prefab"/> under <paramref name="holder"/>, which must be
    /// switched off, and its animator, or null and why not. The copy itself is left switched off.
    /// </summary>
    internal static RevolverActor Copy(GameObject prefab, int index, Transform holder, out string why)
    {
        why = null;
        GameObject copy = null;
        try
        {
            if (holder.gameObject.activeInHierarchy) throw new InvalidOperationException("the holder is switched on");
            copy = UnityEngine.Object.Instantiate(prefab, holder, false);
            copy.name = $"LB8P_Revolver_{Wanted[index].Prefab}";
            copy.SetActive(false);
            var t = copy.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;

            int quiet = Quieten(copy);
            int scripts = Strip(copy, out string left);
            if (left != null)
            {
                why = $"its copy kept scripts the preview could not take off ({left})";
                UnityEngine.Object.Destroy(copy);
                return null;
            }

            Animator rig = null;
            int others = 0, gunParts = 0;
            foreach (var animator in copy.GetComponentsInChildren<Animator>(true))
            {
                if (animator == null) continue;
                if (rig == null && animator.runtimeAnimatorController != null) { rig = animator; continue; }
                animator.enabled = false;   // the gun's: it has no controller, and nothing should ask it anything
                others++;
                gunParts += DressGun(animator.gameObject);
            }
            if (rig == null)
            {
                why = "its copy has no animator with the developers' animations";
                UnityEngine.Object.Destroy(copy);
                return null;
            }
            rig.applyRootMotion = false;
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            int sounds = 0;
            foreach (var source in copy.GetComponentsInChildren<AudioSource>(true))
            {
                if (source == null) continue;
                source.playOnAwake = false;
                source.enabled = false;
                sounds++;
            }

            // Their bounds follow the pose, so the camera frames what is drawn and nothing is cut off as it moves.
            int meshes = 0;
            foreach (var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin == null) continue;
                skin.updateWhenOffscreen = true;
                meshes++;
            }

            Plugin.Log.LogInfo($"[preview] rouletteproto: {Wanted[index].Label}'s copy made: {scripts} script(s) taken off, {quiet} " +
                               $"part(s) that draw by themselves switched off, {sounds} sound source(s) and {others} other animator(s) off, " +
                               $"{meshes} skinned mesh(es), {gunParts} part(s) of its revolver in plain gunmetal");
            return new RevolverActor(index, copy, rig);
        }
        catch (Exception e)
        {
            why = $"its copy could not be made ({e.GetType().Name}: {e.Message})";
            if (copy != null) UnityEngine.Object.Destroy(copy);
            return null;
        }
    }

    // HDRP/Lit's own names for the parts of its look the stand-in sets.
    private const string BaseMap = "_BaseColorMap", BaseColour = "_BaseColor", Metallic = "_Metallic", Smoothness = "_Smoothness";

    /// <summary>A plain, dark gunmetal: the revolver's own pictures are not in the game's files.</summary>
    private static readonly Color GunMetalColour = new(0.16f, 0.16f, 0.17f, 1f);

    /// <summary>The revolver's stand-in look, made at an opening's first copy and destroyed at its close (<see cref="DropGunMetal"/>).</summary>
    private static Material _gunMetal;

    /// <summary>
    /// The revolver drawn as a plain dark gunmetal where its own look is gone. Its material (HDRP's
    /// own, of the game's) has lost its picture in the game's files, so the gun draws pure white,
    /// and its cylinder has no material at all, which Unity draws in its error magenta. A part with
    /// no material, or with one whose picture is missing, draws in the stand-in; a part whose
    /// picture is there keeps its own. Returns how many parts changed.
    /// </summary>
    private static int DressGun(GameObject gun)
    {
        var parts = gun.GetComponentsInChildren<MeshRenderer>(true);
        Material like = null;
        foreach (var part in parts)
        {
            if (part == null) continue;
            foreach (var material in part.sharedMaterials)
                if (like == null && material != null && material.shader != null && material.shader.isSupported) like = material;
        }

        int changed = 0;
        foreach (var part in parts)
        {
            if (part == null) continue;
            var materials = part.sharedMaterials;
            bool any = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material != null && !(material.HasProperty(BaseMap) && material.GetTexture(BaseMap) == null)) continue;
                var metal = GunMetal(like);
                if (metal == null) return changed;
                materials[i] = metal;
                any = true;
            }
            if (!any) continue;
            part.sharedMaterials = materials;
            changed++;
        }
        return changed;
    }

    /// <summary>The stand-in, a copy of the gun's own HDRP material (so its shader and settings stay HDRP's) in plain gunmetal.</summary>
    private static Material GunMetal(Material like)
    {
        if (_gunMetal != null) return _gunMetal;
        if (like == null) return null;
        _gunMetal = new Material(like) { name = "LB8P revolver gunmetal" };
        if (_gunMetal.HasProperty(BaseColour)) _gunMetal.SetColor(BaseColour, GunMetalColour);
        if (_gunMetal.HasProperty(Metallic)) _gunMetal.SetFloat(Metallic, 0.85f);
        if (_gunMetal.HasProperty(Smoothness)) _gunMetal.SetFloat(Smoothness, 0.5f);
        return _gunMetal;
    }

    /// <summary>The stand-in destroyed, at the close: a material is no object's child, so nothing else would.</summary>
    internal static void DropGunMetal()
    {
        try { if (_gunMetal != null) UnityEngine.Object.Destroy(_gunMetal); } catch { }
        _gunMetal = null;
    }

    /// <summary>
    /// Everything on the copy that would draw or look by itself, switched off by kind, not by name:
    /// the 3D text (a name over the player, and the bullet count over the gun with its two grey
    /// boxes), sprites (the player's icons), particle effects (the blood and the gun's flash), and
    /// the head camera (Cinemachine's).
    /// </summary>
    private static int Quieten(GameObject copy)
    {
        var off = new List<GameObject>();
        foreach (var text in copy.GetComponentsInChildren<TextMeshPro>(true))
            if (text != null) off.Add(text.gameObject);
        foreach (var sprite in copy.GetComponentsInChildren<SpriteRenderer>(true))
            if (sprite != null) off.Add(sprite.gameObject);
        foreach (var effect in copy.GetComponentsInChildren<ParticleSystem>(true))
            if (effect != null) off.Add(effect.gameObject);
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (part == null) continue;
            string type = part.GetIl2CppType().Name;
            if (type.StartsWith("Cinemachine", StringComparison.Ordinal)) off.Add(part.gameObject);
        }

        int n = 0;
        foreach (var go in off)
        {
            if (go == null || go == copy || !go.activeSelf) continue;
            go.SetActive(false);
            n++;
        }
        return n;
    }

    /// <summary>
    /// Every script on the copy destroyed, deepest first and each object's last first (a component
    /// that needs another was added after it). It never ran: the copy has never been switched on, so
    /// none of their OnDestroy runs either. <paramref name="left"/> names any that would not go.
    /// </summary>
    private static int Strip(GameObject copy, out string left)
    {
        var parts = new List<MonoBehaviour>();
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (part != null) parts.Add(part);

        int n = 0;
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var part = parts[i];
            if (part == null) continue;
            UnityEngine.Object.DestroyImmediate(part);
            n++;
        }

        left = null;
        var kept = new List<string>();
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (part != null) kept.Add(part.GetIl2CppType().Name);
        if (kept.Count > 0) left = string.Join(", ", kept);
        return n;
    }
}

/// <summary>
/// One character's copy and its animator, driven with the developers' own values
/// (<see cref="RevolverActs"/>). It keeps what their code would have set, so a move knows where the
/// character is: holding the gun, covering, one-handed, dead.
/// </summary>
internal sealed class RevolverActor
{
    // The developers' animator values and states, by name. Checked against the animator before use.
    private static readonly string[] Bools = { "HaveGun", "Hold", "Fire", "Reloading", "DropGun", "Covering", "ArmCut", "DEAD" };
    private const string DirectionName = "Direction";

    private static readonly string[] States =
    {
        "Base Layer.NoGun", "Base Layer.AimSelf", "Base Layer.Left", "Base Layer.Forward", "Base Layer.Right",
        "Base Layer.Reload", "Base Layer.DropGun", "Base Layer.Covering", "Base Layer.ArmOff",
    };
    private static readonly string[] GunStates = { "GunLayer.Idle", "GunLayer.Hold", "GunLayer.Fire" };
    private const string GunLayerName = "GunLayer", OneHandLayerName = "LeftLayer", DeadLayerName = "Dead";
    private const string DeadState = "Dead.Dead";

    private static readonly Dictionary<int, string> Names = new();
    private static int _haveGun, _hold, _fire, _reloading, _dropGun, _covering, _armCut, _dead, _direction;
    private static bool _hashed;

    internal readonly int Index;
    internal readonly GameObject Root;
    internal readonly Animator Rig;

    /// <summary>The name the player knows the character by, in English (shown through Words.T).</summary>
    internal string Label => RevolverCast.Wanted[Index].Label;

    internal int GunLayer = -1, OneHandLayer = -1, DeadLayer = -1;

    /// <summary>Checked against its animator once it is first switched on: null when it is all there.</summary>
    internal bool Checked { get; private set; }
    internal string Broken { get; private set; }

    /// <summary>Where the camera looks and how much it must take in, found once its first pose is up.</summary>
    internal bool Framed;
    internal Vector3 Centre;
    internal Vector3 Extents;

    internal bool HaveGun { get; private set; }
    internal int Direction { get; private set; }
    internal bool Covering { get; private set; }
    internal bool ArmCut { get; private set; }
    internal bool OneHanded { get; private set; }
    internal bool Dead { get; private set; }

    internal RevolverActor(int index, GameObject root, Animator rig)
    {
        Index = index;
        Root = root;
        Rig = rig;
        Hash();
    }

    internal bool Alive => Root != null && Rig != null;

    private static void Hash()
    {
        if (_hashed) return;
        _haveGun = Name("HaveGun");
        _hold = Name("Hold");
        _fire = Name("Fire");
        _reloading = Name("Reloading");
        _dropGun = Name("DropGun");
        _covering = Name("Covering");
        _armCut = Name("ArmCut");
        _dead = Name("DEAD");
        _direction = Name(DirectionName);
        foreach (string state in States) Name(state);
        foreach (string state in GunStates) Name(state);
        Name(DeadState);
        Name("LeftLayer.New State");
        Name("Dead.New State");
        _hashed = true;
    }

    private static int Name(string name)
    {
        int hash = Animator.StringToHash(name);
        Names[hash] = name;
        return hash;
    }

    /// <summary>
    /// Every value, state and layer the moves use, asked of the switched-on animator. Anything
    /// missing keeps this character out of the preview, with the reason (<see cref="Broken"/>).
    /// </summary>
    internal string Check()
    {
        if (Checked) return Broken;
        Checked = true;
        Broken = CheckNow();
        return Broken;
    }

    private string CheckNow()
    {
        if (!Alive) return "its copy went";
        if (!Rig.isActiveAndEnabled) return "its animator is not switched on";
        Hash();

        var have = new Dictionary<int, AnimatorControllerParameterType>();
        var parameters = Rig.parameters;
        if (parameters == null || parameters.Length == 0) return "its animator lists no values";
        foreach (var p in parameters)
            if (p != null) have[p.nameHash] = p.type;

        foreach (string name in Bools)
        {
            if (!have.TryGetValue(Animator.StringToHash(name), out var type)) return $"its animator has no {name}";
            if (type != AnimatorControllerParameterType.Bool) return $"its animator's {name} is not a yes or no";
        }
        if (!have.TryGetValue(_direction, out var direction)) return $"its animator has no {DirectionName}";
        if (direction != AnimatorControllerParameterType.Int) return $"its animator's {DirectionName} is not a number";

        GunLayer = Layer(GunLayerName);
        OneHandLayer = Layer(OneHandLayerName);
        DeadLayer = Layer(DeadLayerName);
        if (GunLayer < 0 || OneHandLayer < 0 || DeadLayer < 0)
            return $"its animator has not the layers {GunLayerName}, {OneHandLayerName} and {DeadLayerName}";

        foreach (string state in States)
            if (!Rig.HasState(0, Animator.StringToHash(state))) return $"its animator has no {state}";
        foreach (string state in GunStates)
            if (!Rig.HasState(GunLayer, Animator.StringToHash(state))) return $"its animator has no {state}";
        if (!Rig.HasState(DeadLayer, Animator.StringToHash(DeadState))) return $"its animator has no {DeadState}";
        return null;
    }

    private int Layer(string name)
    {
        try { return Rig.GetLayerIndex(name); }
        catch { return -1; }
    }

    // ------------------------------------------------------------------ the developers' values

    internal void Aim(int seat)
    {
        Set(_covering, false);
        Covering = false;
        Set(_dropGun, false);
        Set(_reloading, false);
        Rig.SetInteger(_direction, seat);
        Direction = seat;
        Set(_haveGun, true);
        HaveGun = true;
    }

    /// <summary>
    /// The values a move holds only for a while (cocked, firing, reloading, putting the gun down) let
    /// go, so a move that cuts another short never leaves the character waiting on one forever.
    /// </summary>
    internal void Settle()
    {
        Set(_hold, false);
        Set(_fire, false);
        Set(_reloading, false);
        Set(_dropGun, false);
    }

    internal void Cock(bool on) => Set(_hold, on);

    internal void Shoot(bool on) => Set(_fire, on);

    internal void Reloading(bool on) => Set(_reloading, on);

    internal void PutDown(bool on) => Set(_dropGun, on);

    internal void GunAway()
    {
        Set(_haveGun, false);
        HaveGun = false;
    }

    internal void Cover(bool on)
    {
        if (on) GunAway();
        Set(_covering, on);
        Covering = on;
    }

    internal void CutArm()
    {
        Set(_covering, false);
        Covering = false;
        Set(_armCut, true);
        ArmCut = true;
    }

    internal void OneHand()
    {
        if (OneHandLayer >= 0) Rig.SetLayerWeight(OneHandLayer, 1f);
        OneHanded = true;
    }

    internal void Die()
    {
        Set(_dead, true);
        if (DeadLayer >= 0) Rig.SetLayerWeight(DeadLayer, 1f);
        Dead = true;
    }

    /// <summary>Back as it was made: no gun out, both arms, alive, every value off.</summary>
    internal void Again()
    {
        if (!Alive) return;
        Rig.Rebind();
        foreach (string name in Bools) Rig.SetBool(Animator.StringToHash(name), false);
        Rig.SetInteger(_direction, 0);
        if (OneHandLayer >= 0) Rig.SetLayerWeight(OneHandLayer, 0f);
        if (DeadLayer >= 0) Rig.SetLayerWeight(DeadLayer, 0f);
        HaveGun = Covering = ArmCut = OneHanded = Dead = false;
        Direction = 0;
    }

    private void Set(int hash, bool on) => Rig.SetBool(hash, on);

    // ------------------------------------------------------------------ for the test driver

    /// <summary>The state each layer is in, by the developers' names, and the two extra layers' weights.</summary>
    internal string Pose()
    {
        if (!Alive || !Checked || Broken != null) return "no pose";
        Hash();
        string Of(int layer)
        {
            if (layer < 0) return "-";
            var info = Rig.GetCurrentAnimatorStateInfo(layer);
            string name = Names.TryGetValue(info.fullPathHash, out var known) ? known : $"#{info.fullPathHash:x8}";
            return $"{name} {info.normalizedTime:0.00}{(Rig.IsInTransition(layer) ? " (blending)" : "")}";
        }
        return $"{Of(0)}; {Of(GunLayer)}; one-handed layer {Rig.GetLayerWeight(OneHandLayer):0.0}; death layer {Rig.GetLayerWeight(DeadLayer):0.0} at {Of(DeadLayer)}";
    }

    internal string Says() =>
        $"gun {(HaveGun ? "out" : "down")}, aim {Direction}, covering {Covering}, arm hit {ArmCut}, one-handed {OneHanded}, dead {Dead}";
}
