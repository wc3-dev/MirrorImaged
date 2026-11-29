using MirrorImaged.Data;

namespace MirrorImaged.Natives;

// An ability type's tooltips, icons, button places, cooldown, mana cost and sounds, as the probe abilities-types reads and
// sets them (facts, "Abilities"; game-facts, "Spells and abilities" and "Files and Preload"). They are the game's
// for every player here, a run being one machine; the game keeps them per player. A text is kept for each entry the
// data has for it, a tooltip a level: a level outside them reads the last, and a set there is lost (game-facts: 100
// pieces read back 3 on a 100-level copy without tooltips). The getters read an ability's, a unit's, an item's or an
// upgrade's (probe abilities-types: hfoo's "Train Footman").
public sealed partial class GameNatives
{
    const string AbilityTypesProbe = "facts, Abilities: probe abilities-types (11-08)";
    const string Temp = @"ReplaceableTextures\CommandButtons\BTNTemp.blp";

    readonly Dictionary<(ObjectKind Kind, int Id, int Field, int At), string> _texts = []; // the type setters'
    readonly Dictionary<(int Id, string Column, int Element), int> _buttons = []; // BlzSetAbilityPosX's and the rest

    GameObject? Described(int id) =>
        Data.Object(ObjectKind.Ability, id) ?? Data.Object(ObjectKind.Unit, id) ?? Data.Object(ObjectKind.Item, id) ?? Data.Object(ObjectKind.Upgrade, id);

    // What a text the data lacks reads (probe abilities-types)
    static string Missing(string column) => column.ToLowerInvariant() switch
    {
        "tip" or "untip" or "researchtip" => "Tool tip missing!",
        "art" or "unart" or "researchart" => Temp,
        _ => "",
    };

    static bool IsIcon(string column) => column.ToLowerInvariant() is "art" or "unart" or "researchart";

    static bool IsPlace(string column) => column.ToLowerInvariant() is "buttonpos" or "unbuttonpos" or "researchbuttonpos";

    // A text's entries: an icon's one; a field without levels one if the data has it; a tooltip a level up to the last
    // the data has one for (a map's "-" counts: game-facts, 100 levels held)
    static int Entries(GameObject type, int field, Field where)
    {
        if (IsIcon(where.Column)) return 1;
        if (where.PerLevel == PerLevel.None) return type.Text(field) is null ? 0 : 1;
        var count = 0;
        for (var level = 1; level <= type.Levels; level++)
            if (type.Text(field, level) is not null) count = level;
        return count;
    }

    string TypeText(GameObject type, int field, Field where, int at) =>
        _texts.TryGetValue((type.Kind, type.Id, field, at), out var set) ? set
        : type.Text(field, where.PerLevel == PerLevel.None ? 0 : at + 1) ?? Missing(where.Column);

    string TypeText(int id, string column, int level)
    {
        if (Described(id) is not { } type || Data.FieldAt(type.Kind, column) is not { } field || Data.Field(type.Kind, field) is not { } where) return Missing(column);
        var count = Entries(type, field, where);
        return count == 0 ? Missing(column) : TypeText(type, field, where, level >= 0 && level < count ? level : count - 1);
    }

    // An empty text, an id of nothing and a level outside the entries change nothing (probe abilities-types)
    void SetTypeText(int id, string column, string? text, int level)
    {
        if (text is { Length: > 0 } && Described(id) is { } type && Data.FieldAt(type.Kind, column) is { } field && Data.Field(type.Kind, field) is { } where
            && level >= 0 && level < Entries(type, field, where))
            _texts[(type.Kind, type.Id, field, level)] = text;
    }

    int TypePlace(int id, string column, int element) =>
        _buttons.TryGetValue((id, column.ToLowerInvariant(), element), out var set) ? set
        : Described(id) is { } type && Data.FieldAt(type.Kind, column, element) is { } field ? type.Integer(field) : 0;

    // A column from 0 to 3, a row from 0 to 2, for any id (probe abilities-types: 7 and -1 not kept, an unknown id's kept)
    void SetTypePlace(int id, string column, int element, int value)
    {
        if (value >= 0 && value <= (element == 0 ? 3 : 2)) _buttons[(id, column.ToLowerInvariant(), element)] = value;
    }

    /// <summary>
    /// The tooltip of the level (from 0), the last level's past them and at -1; "Tool tip missing!" for an id of nothing
    /// and a buff (probe abilities-types; game-facts: "Holy Light - [|cffffcc00Level 1|r]").
    /// </summary>
    /// <remarks>Close: The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5).</remarks>
    [Native(Level.Close, Fact = AbilityTypesProbe + "; game-facts.md, Files and Preload: tooltips (11-03)", Reason = "The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5)")]
    public string? BlzGetAbilityTooltip(int abilCode, int level) => TypeText(abilCode, "Tip", level);

    /// <summary>Sets the level's tooltip, kept only within the levels the data has tooltips for; "" isn't kept (probe abilities-types; game-facts, Files and Preload).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08); game-facts.md, Files and Preload: tooltips (11-03)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe + "; game-facts.md, Files and Preload: tooltips (11-03)")]
    public void BlzSetAbilityTooltip(int abilCode, string? tooltip, int level) => SetTypeText(abilCode, "Tip", tooltip, level);

    /// <summary>
    /// As the tooltip, "" where there is none, its <c>&lt;id,column&gt;</c> tags filled (<see cref="ParseTags"/>).
    /// </summary>
    /// <remarks>Close: measured in part (game-facts.md, Spells and abilities: tooltip tags and ParseTags (10-29, 11-08); MirrorImaged probe data-tags); the tags are filled by ParseTags, whose columns are measured in part.</remarks>
    [Native(Level.Close, Fact = TagFacts)]
    public string? BlzGetAbilityExtendedTooltip(int abilCode, int level) => ParseTags(TypeText(abilCode, "Ubertip", level));

    /// <summary>Sets the level's extended tooltip, kept only within the levels the data has tooltips for; "" isn't kept.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08); game-facts.md, Files and Preload: tooltips (11-03)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe + "; game-facts.md, Files and Preload: tooltips (11-03)")]
    public void BlzSetAbilityExtendedTooltip(int abilCode, string? extendedTooltip, int level) => SetTypeText(abilCode, "Ubertip", extendedTooltip, level);

    /// <summary>The learn tooltip, one for every level with its <c>%d</c> (game-facts; probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08); game-facts.md, Spells and abilities: BlzGetAbilityResearchTooltip keeps its %d (10-14)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe + "; game-facts.md, Spells and abilities: BlzGetAbilityResearchTooltip keeps its %d (10-14)")]
    public string? BlzGetAbilityResearchTooltip(int abilCode, int level) => TypeText(abilCode, "Researchtip", level);

    /// <summary>Sets the learn tooltip at level 0, the one it has; another level isn't kept (probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityResearchTooltip(int abilCode, string? researchTooltip, int level) => SetTypeText(abilCode, "Researchtip", researchTooltip, level);

    /// <summary>The learn extended tooltip, one for every level, its tags filled.</summary>
    /// <remarks>Close: measured in part (game-facts.md, Spells and abilities: tooltip tags and ParseTags (10-29, 11-08); MirrorImaged probe data-tags); the tags are filled by ParseTags, whose columns are measured in part.</remarks>
    [Native(Level.Close, Fact = TagFacts)]
    public string? BlzGetAbilityResearchExtendedTooltip(int abilCode, int level) => ParseTags(TypeText(abilCode, "Researchubertip", level));

    /// <summary>As BlzSetAbilityResearchTooltip, for the learn extended tooltip.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityResearchExtendedTooltip(int abilCode, string? researchExtendedTooltip, int level) => SetTypeText(abilCode, "Researchubertip", researchExtendedTooltip, level);

    /// <summary>The turn-off tooltip ("Deactivate Divine Shield", one for every level); "Tool tip missing!" without (probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public string? BlzGetAbilityActivatedTooltip(int abilCode, int level) => TypeText(abilCode, "Untip", level);

    /// <summary>Kept only within the entries the data has: Holy Light, without one, keeps none (probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityActivatedTooltip(int abilCode, string? tooltip, int level) => SetTypeText(abilCode, "Untip", tooltip, level);

    /// <summary>"" without one, its tags filled.</summary>
    /// <remarks>Close: measured in part (game-facts.md, Spells and abilities: tooltip tags and ParseTags (10-29, 11-08); MirrorImaged probe data-tags); the tags are filled by ParseTags, whose columns are measured in part.</remarks>
    [Native(Level.Close, Fact = TagFacts)]
    public string? BlzGetAbilityActivatedExtendedTooltip(int abilCode, int level) => ParseTags(TypeText(abilCode, "Unubertip", level));

    /// <summary>As BlzSetAbilityActivatedTooltip, for the turn-off extended tooltip: kept only within the entries the data has.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityActivatedExtendedTooltip(int abilCode, string? extendedTooltip, int level) => SetTypeText(abilCode, "Unubertip", extendedTooltip, level);

    /// <summary>The button's icon; BTNTemp for an id of nothing (probe abilities-types).</summary>
    /// <remarks>Close: The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5).</remarks>
    [Native(Level.Close, Fact = AbilityTypesProbe, Reason = "The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5)")]
    public string? BlzGetAbilityIcon(int abilCode) => TypeText(abilCode, "Art", 0);

    /// <summary>Sets the icon, which the type's abilities on units read unless their own was set; an id of nothing keeps none (probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityIcon(int abilCode, string? iconPath) => SetTypeText(abilCode, "Art", iconPath, 0);

    /// <summary>The turned-on icon; BTNTemp without one (game-facts; probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08); game-facts.md, Spells and abilities: BTNTemp (10-14)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe + "; game-facts.md, Spells and abilities: BTNTemp (10-14)")]
    public string? BlzGetAbilityActivatedIcon(int abilCode) => TypeText(abilCode, "Unart", 0);

    /// <summary>Sets the turned-on icon; an id of nothing keeps none.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityActivatedIcon(int abilCode, string? iconPath) => SetTypeText(abilCode, "Unart", iconPath, 0);

    /// <summary>The button's column from the left (game-facts; probe abilities-types).</summary>
    /// <remarks>Close: The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5).</remarks>
    [Native(Level.Close, Fact = AbilityTypesProbe + "; game-facts.md, Spells and abilities: BlzGetAbilityPosX/Y (10-14)", Reason = "The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5)")]
    public int BlzGetAbilityPosX(int abilCode) => TypePlace(abilCode, "Buttonpos", 0);

    /// <summary>The button's row from the top.</summary>
    /// <remarks>Close: The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5).</remarks>
    [Native(Level.Close, Fact = AbilityTypesProbe + "; game-facts.md, Spells and abilities: BlzGetAbilityPosX/Y (10-14)", Reason = "The game reads an ability file the map imports in place of its own; here it is not read (facts check 11-28, FrameData-5)")]
    public int BlzGetAbilityPosY(int abilCode) => TypePlace(abilCode, "Buttonpos", 1);

    /// <summary>Kept from 0 to 3, for any id, an unknown one too (probe abilities-types).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityPosX(int abilCode, int x) => SetTypePlace(abilCode, "Buttonpos", 0, x);

    /// <summary>Kept from 0 to 2 (probe abilities-types: -1 isn't).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityPosY(int abilCode, int y) => SetTypePlace(abilCode, "Buttonpos", 1, y);

    /// <summary>The turned-on button's column from the left.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public int BlzGetAbilityActivatedPosX(int abilCode) => TypePlace(abilCode, "UnButtonpos", 0);

    /// <summary>The turned-on button's row from the top.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public int BlzGetAbilityActivatedPosY(int abilCode) => TypePlace(abilCode, "UnButtonpos", 1);

    /// <summary>Kept from 0 to 3, for any id, an unknown one too, as BlzSetAbilityPosX keeps it.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityActivatedPosX(int abilCode, int x) => SetTypePlace(abilCode, "UnButtonpos", 0, x);

    /// <summary>Kept from 0 to 2, as BlzSetAbilityPosY keeps it.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public void BlzSetAbilityActivatedPosY(int abilCode, int y) => SetTypePlace(abilCode, "UnButtonpos", 1, y);

    /// <summary>The type's cooldown at the level (from 0) from its data, which a unit's sets don't change; 0 past its levels and for an id of nothing (probe abilities-fields).</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probes abilities-fields, abilities-columns and abilities-sets (11-08)).</remarks>
    [Native(Level.Exact, Fact = FieldsProbe)]
    public float BlzGetAbilityCooldown(int abilId, int level) =>
        Data.Object(ObjectKind.Ability, abilId) is { } type && level >= 0 && level < type.Levels ? type.Real(Cooldown, level + 1) : 0;

    /// <summary>The type's mana cost at the level (from 0) from its data, which a unit's sets don't change; 0 past its levels and for an id of nothing.</summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probes abilities-fields, abilities-columns and abilities-sets (11-08)).</remarks>
    [Native(Level.Exact, Fact = FieldsProbe)]
    public int BlzGetAbilityManaCost(int abilId, int level) =>
        Data.Object(ObjectKind.Ability, abilId) is { } type && level >= 0 && level < type.Levels ? type.Integer(ManaCost, level + 1) : 0;

    /// <summary>
    /// An ability's or a buff's sound label, looped for <c>SOUND_TYPE_EFFECT_LOOPED</c> and the effect's for any other
    /// type, nil too; "" without (probe abilities-types: Stampede's, Aerial Shackles' buff's loop). A unit's ability's own
    /// set doesn't change it.
    /// </summary>
    /// <remarks>Exact: matches the game wherever measured (facts, Abilities: probe abilities-types (11-08)).</remarks>
    [Native(Level.Exact, Fact = AbilityTypesProbe)]
    public string? GetAbilitySoundById(int abilityId, soundtype? t) =>
        SoundOf(ObjectKind.Ability, abilityId, t) ?? SoundOf(ObjectKind.Buff, abilityId, t) ?? "";

    // "" for every string tried: each of the 1,072 abilities' and buffs' ids, names and sound labels, as each kind of sound (probes abilities-types
    // and abilities-sound-names, D792); what the by-string native reads, if anything, wasn't found
    /// <summary>Always an empty string: the game read "" for every ability and buff id, name and sound label tried.</summary>
    /// <remarks>Exact: matches the game wherever measured (probes abilities-types and abilities-sound-names (11-21, D792)).</remarks>
    [Native(Level.Exact, Fact = "probes abilities-types and abilities-sound-names (11-21, D792)")]
    public string? GetAbilitySound(string? abilityString, soundtype? t) => "";

    string? SoundOf(ObjectKind kind, int id, soundtype? t) =>
        Data.Object(kind, id) is { } type && Data.FieldAt(kind, t?.Id == 1 ? "Effectsoundlooped" : "Effectsound") is { } field ? type.Text(field) ?? "" : null;
}
