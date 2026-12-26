using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using PKForge.Domain;
using PKForge.Engine.RadicalRed;
using PKHeX.Core;

namespace PKForge.Engine.BoundlessBlack2;

/// <summary>
/// A Boundless Black 2 Pokémon outside its save: the decrypted 136-byte PK5 record, in the hack's ids
/// (see <see cref="BoundlessBlack2Mon"/>). An official game reads it as a Black 2 PK5 when Generation 5
/// has all of it (species, form, ability, item, moves and ball), else whole in the newest format.
/// </summary>
internal sealed class BoundlessBlack2Entity : IHackRecord, IHackArrivals
{
    public static readonly BoundlessBlack2Entity Instance = new();
    public const string Format = "PK5BB2";

    private static BoundlessBlack2Data Data => BoundlessBlack2Data.Instance;

    string IHackRecord.Format => Format;
    string IHackRecord.Game => BoundlessBlack2EngineSession.GameName;
    string IHackRecord.SnapshotTag => BoundlessBlack2EngineSession.SnapshotTag;
    public bool Fits(byte[] bytes) => bytes.Length == BoundlessBlack2Mon.StoredSize;
    public string? HomeRefusal(byte[] bytes) => null;

    public string? Arrival(byte[] bytes, string? format, List<string>? adjustments)
    {
        Welcome(bytes, format, out var refusal, adjustments);
        return refusal;
    }

    private static BoundlessBlack2Mon? Open(byte[] bytes) =>
        bytes.Length == BoundlessBlack2Mon.StoredSize && BoundlessBlack2Mon.FromPlain(bytes) is { IsEmpty: false, LooksValid: true } mon ? mon : null;

    /// <summary>The PKHeX form and sprite traits of the Pokémon's form (form 0 for one PKHeX has no twin of).</summary>
    internal static (int Form, SpriteTraits Traits) LookOf(BoundlessBlack2Mon mon)
    {
        var (form, traits) = Data.FormOf(mon.Species, mon.Form);
        return (Math.Max(form, 0), traits with { Female = mon.Gender == 1 });
    }

    /// <summary>The held item's PKHeX id: 0 for none, -1 for one only the hack has.</summary>
    internal static int HeldItemId(BoundlessBlack2Mon mon) =>
        mon.HeldItem == 0 ? 0 : Data.ItemToNational(mon.HeldItem) is > 0 and var national ? national : -1;

    private static int LevelOf(BoundlessBlack2Mon mon) =>
        Math.Clamp((int)Experience.GetLevel(mon.Experience, (byte)Data.GrowthRate(mon.Species)), 1, 100);

    public BankEntryInfo? Describe(byte[] bytes, string sourceName)
    {
        if (Open(bytes) is not { } mon) return null;
        var (form, traits) = LookOf(mon);
        return new BankEntryInfo(Data.NationalIdOf(mon.Species), form, mon.IsShiny,
            mon.IsNicknamed ? mon.Nickname : Data.SpeciesName(mon.Species), LevelOf(mon), 5, sourceName, Format, HeldItemId(mon), traits);
    }

    public (bool IsEgg, int Gender, int Ball, int HeldItem)? Facts(byte[] bytes) =>
        Open(bytes) is { } mon ? (mon.IsEgg, mon.Gender, mon.Ball, HeldItemId(mon)) : null;

    public string? Soul(byte[] bytes) =>
        Open(bytes) is { } mon ? ParkIdentity.Soul(mon.Pid, null, mon.OriginalTrainerName, mon.TrainerId) : null;

    public ISaveEngineSession? Host(byte[] bytes, string? displayName)
    {
        if (Open(bytes) is null) return null;
        var session = new BoundlessBlack2EngineSession(BoundlessBlack2Format.BlankImage(), displayName);
        if (session.ImportSlot(0, 0, bytes, Format)) return session;
        session.Dispose();
        return null;
    }

    public (byte[] Data, int LevelBefore, int LevelAfter, uint Exp, int Friendship)? Grow(byte[] bytes, uint exp, int friendship, Func<int, int>? maxLevel)
    {
        if (Open(bytes) is not { } mon) return null;
        var before = LevelOf(mon);
        if (mon.IsEgg) return (bytes.ToArray(), before, before, 0, 0);
        var cap = Experience.GetEXP((byte)HackMon.LevelCap(maxLevel, before), (byte)Data.GrowthRate(mon.Species));
        var (gained, closer) = HackMon.Gain(mon.Experience, mon.Friendship, exp, friendship, cap);
        mon.Experience += gained;
        mon.Friendship += closer;
        var grown = mon.Plain();
        BinaryPrimitives.WriteUInt16LittleEndian(grown.AsSpan(6), Checksums.Add16(grown.AsSpan(8)));
        return (grown, before, LevelOf(mon), gained, closer);
    }

    public CfruTraveler.Reading? Read(byte[] bytes, GameVersion origin, out string? refusal)
    {
        refusal = null;
        if (Open(bytes) is not { } mon) return null;
        var notes = new List<string>();
        if (Retail(mon, origin, notes) is { } pk5) return new CfruTraveler.Reading(pk5, null, notes);
        return Whole(mon).Read(origin, out refusal);
    }

    // Black 2's last species, item, move and ball.
    private const int LastSpecies5 = 649, LastItemB2 = 638, LastMove5 = 559, LastBall5 = 25;

    /// <summary>
    /// The Black 2 PK5 of a Pokémon that has nothing Generation 5 lacks, or null when it does: it is then
    /// read whole. Its ability is the one <paramref name="origin"/> reads (<see cref="AbilityIn"/>).
    /// </summary>
    private static PK5? Retail(BoundlessBlack2Mon mon, GameVersion origin, List<string> notes)
    {
        var national = Data.NationalIdOf(mon.Species);
        var (form, traits) = Data.FormOf(mon.Species, mon.Form);
        var ability = Data.AbilityToNational(mon.Ability);
        var item = mon.HeldItem == 0 ? 0 : Data.ItemToNational(mon.HeldItem);
        if (national is < 1 or > LastSpecies5 || form < 0 || traits.Gigantamax
            || form >= Math.Max((int)PersonalTable.B2W2[(ushort)national].FormCount, 1)
            || ability < 1
            || mon.HeldItem != 0 && item is < 1 or > LastItemB2
            || mon.Moves.Any(move => move > LastMove5)
            || mon.Ball is < 1 or > LastBall5)
            return null;
        var data = mon.Plain();
        data.AsSpan(0x43, 5).Clear(); // the hack's mark for abilities past 255
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(0x0A), (ushort)item);
        data[0x40] = (byte)(data[0x40] & 7 | form << 3);
        var pk = new PK5(data);
        // The slot is where the hack's own data has the ability; a Pokémon from Generation 3 or 4 may say otherwise by its PID.
        var slot = mon.HiddenAbility ? 2 : Array.IndexOf(Data.Abilities(mon.Species, mon.Form), mon.Ability) is (0 or 1) and var at ? at : (int)(mon.Pid >> 16 & 1);
        if (AbilityIn(origin, pk, ability, slot, notes) is not { } read) return null;
        pk.Ability = read;
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>
    /// The ability <paramref name="origin"/> reads for <paramref name="pk"/>, whose ability in the hack is
    /// <paramref name="ability"/>, in <paramref name="slot"/>. The hack gives the species the newest games' abilities (Gengar has Cursed
    /// Body): a game whose species never has it takes the one of the same slot, as a Pokémon arriving in the
    /// hack does. Null when Black 2's record cannot hold the ability the game reads (an id past 255).
    /// A hidden ability going to Generation 3 or 4 is the converter's to replace, which it says.
    /// </summary>
    private static int? AbilityIn(GameVersion origin, PK5 pk, int ability, int slot, List<string> notes)
    {
        var personal = origin.Generation is >= 3 and <= 9 ? GameData.GetPersonal(origin) : null;
        if (personal is null || !personal.IsPresentInGame(pk.Species, pk.Form)) // the converter refuses it
            return ability <= byte.MaxValue ? ability : null;
        var info = personal.GetFormEntry(pk.Species, pk.Form);
        var has = false;
        for (var i = 0; i < info.AbilityCount; i++)
            has |= info.GetAbilityAtIndex(i) == ability;
        if (has || slot >= info.AbilityCount && origin.Generation < 5)
            return ability <= byte.MaxValue ? ability : null;
        if (slot >= info.AbilityCount || info.GetAbilityAtIndex(slot) == 0) slot = 0;
        var read = info.GetAbilityAtIndex(slot);
        if (read > byte.MaxValue) return null;
        var strings = GameInfo.GetStrings("en");
        notes.Add($"Su habilidad {Data.AbilityName(Data.AbilityFromNational(ability))} se convierte en {Label(strings.abilitylist, read)}: "
            + $"{Label(strings.specieslist, pk.Species)} no puede tenerlo en {Label(strings.gamelist, (int)origin)}.");
        return read;
    }

    // ── Pokémon arriving from other games ──

    private const string Game = "Boundless Black 2";

    private static readonly Lazy<SaveFile> Black2 = new(() => BlankSaveFile.Get(GameVersion.B2, "PKForge", LanguageID.English));

    /// <summary>
    /// Another game's Pokémon (<paramref name="bytes"/> recorded as <paramref name="format"/>) as Boundless
    /// Black 2 stores it, or null with the reason it cannot come. An official Pokémon is read as it is;
    /// another ROM hack's the way an official Black 2 reads it, with what that leaves behind. What changes
    /// on the way goes into <paramref name="adjustments"/>.
    /// </summary>
    internal static BoundlessBlack2Mon? Welcome(byte[] bytes, string? format, out string? refusal, List<string>? adjustments = null)
    {
        refusal = null;
        PKM? entity;
        string? hack = null;
        if (HackEntity.Recognize(format, bytes) is { } recorded)
        {
            var reading = HackEntity.For(bytes, recorded, Black2.Value, out refusal);
            entity = reading?.Entity;
            hack = reading?.Hack;
            if (reading is not null) adjustments?.AddRange(reading.Notes);
        }
        else
        {
            entity = EntityBytes.Parse(bytes, format, EntityContext.Gen5);
        }
        if (entity is null || entity.Species == 0)
        {
            refusal ??= "It is not a readable Pokémon file.";
            return null;
        }
        return Arrive(entity, hack, out refusal, adjustments);
    }

    /// <summary>
    /// <paramref name="entity"/> as Boundless Black 2 stores it, or null with the reason: the hack lacks its
    /// species, form, a move or its held item, or it is an egg of a later game. Generation 3 and 4 take Poké
    /// Transfer, PKHeX's own route into Generation 5, and a Generation 5 Pokémon comes as it is; any other
    /// (a Generation 1 or 2 one through its Virtual Console transfer) is fitted to Black 2's record field by
    /// field. The hack's tables then give its ids, and the PID agrees with what the game reads from it.
    /// <paramref name="hack"/> names the ROM hack a reading came from: its origin was never an official game's.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "Las subclases de PKM se conservan: PKHeX.Core se consume completo y EntityBlank hace referencia a cada tipo de entidad.")]
    internal static BoundlessBlack2Mon? Arrive(PKM entity, string? hack, out string? refusal, List<string>? adjustments = null)
    {
        refusal = null;
        var strings = GameInfo.GetStrings("en");
        var name = Label(strings.specieslist, entity.Species);
        if (entity.Species > entity.MaxSpeciesID)
        {
            refusal = "It is not a readable Pokémon file.";
            return null;
        }
        var species = Data.SpeciesFromNational(entity.Species);
        if (species == 0)
        {
            refusal = $"{name} no existe en {Game}.";
            return null;
        }
        // Generation 6's cosplay Pikachu carry the form numbers later games gave its caps.
        if (entity is { Context: EntityContext.Gen6, Species: (ushort)Species.Pikachu, Form: not 0 } || Data.GameForm(species, entity.Form) < 0)
        {
            refusal = $"{name} tiene una forma que {Game} no tiene.";
            return null;
        }
        // Poké Transfer and the Virtual Console's Poké Transporter take no eggs, and Generation 5 cannot hold a later one.
        if (entity.IsEgg && entity.Format != 5)
        {
            refusal = $"Solo un huevo de un juego de Generación 5 puede ir a {Game}: eclosiona primero.";
            return null;
        }
        var source = entity.Format switch
        {
            <= 2 => EntityConverter.ConvertToType(entity, typeof(PK7), out _),
            3 or 4 => BattleRevolutionTrainers.Convert(entity, typeof(PK5), out _),
            _ => entity,
        };
        var form = source is null ? -1 : Data.GameForm(species, source.Form); // Poké Transfer takes Arceus's plate
        if (source is null || form < 0)
        {
            refusal = $"PKForge no puede llevar {name} a {Game}.";
            return null;
        }
        int[] moves = [source.Move1, source.Move2, source.Move3, source.Move4];
        if (moves.FirstOrDefault(move => move != 0 && !Data.IsKnownMove(move)) is var missing and not 0)
        {
            refusal = $"{name} sabe {Label(strings.movelist, missing)}, un movimiento {Game} no tiene.";
            return null;
        }
        var item = source.HeldItem == 0 ? 0 : Data.ItemFromNational(source.HeldItem);
        if (source.HeldItem != 0 && item == 0)
        {
            refusal = $"{name} tiene {ItemLabel(source)}, que {Game} no tiene.";
            return null;
        }

        // The ability in the same slot when the hack gives the species another one, as a Pokémon leaving it does.
        var abilities = Data.Abilities(species, form);
        var slot = source.AbilityNumber switch { 4 => 2, 2 => 1, _ => 0 };
        // Generation 3 and 4 tell the slot by another bit than Generation 5 reads: their own data says which.
        if (entity.Format is 3 or 4 && entity.PersonalInfo.GetIndexOfAbility(entity.Ability) is (0 or 1) and var own) slot = own;
        var wanted = Data.AbilityFromNational(source.Ability);
        var at = wanted == 0 ? -1 : abilities[slot] == wanted ? slot : Array.IndexOf(abilities, wanted);
        if (at < 0)
        {
            at = slot == 2 && abilities[2] != 0 ? 2 : slot == 1 && abilities[1] != 0 ? 1 : 0;
            if (abilities[at] == 0)
            {
                refusal = $"{name} no tiene habilidad en los datos de {Game}.";
                return null;
            }
            adjustments?.Add($"Su habilidad {Label(strings.abilitylist, source.Ability)} pasa a ser {Data.AbilityName(abilities[at])}: {name} no puede tenerla en {Game}.");
        }

        var pk5 = source is PK5 official ? (PK5)official.Clone() : Fitted(source, hack, species, adjustments);
        if (entity.Format is 3 or 4 && pk5.MetLocation == Locations.Transfer4)
            adjustments?.Add($"Viene a través de Poké Transfer, como en Negro 2: su ubicación de encuentro se convierte en {LocationNames.Of(pk5, Locations.Transfer4, false)}.");
        var mon = BoundlessBlack2Mon.FromPlain(pk5.Data[..BoundlessBlack2Mon.StoredSize]);
        mon.Species = species;
        mon.Form = form;
        mon.HeldItem = item;
        mon.Ability = abilities[at];
        mon.HiddenAbility = at == 2;
        // A Generation 3 to 5 PID stays as Black 2 receives it; a later one is free, so bit 16 picks the slot
        // the game evolves it with. Flipping it moves the shiny value by one, which never crosses 8.
        if (at < 2 && abilities[0] != abilities[1] && (hack is not null || source.Generation is not (>= 3 and <= 5)))
            mon.Pid = mon.Pid & ~0x1_0000u | (uint)at << 16;
        if (source.Ball is < 1 or > LastBall5)
        {
            mon.Ball = (int)Ball.Poke;
            adjustments?.Add($"Su {Label(strings.balllist, source.Ball)} se convierte en Poké Ball: la Generación 5 no la tiene.");
        }
        int[] ups = [source.Move1_PPUps, source.Move2_PPUps, source.Move3_PPUps, source.Move4_PPUps];
        mon.Moves = moves;
        mon.PpUps = [.. ups.Select((up, i) => moves[i] == 0 ? 0 : Math.Clamp(up, 0, 3))];
        mon.Pp = [.. moves.Select((move, i) => move == 0 ? 0 : Data.MoveBasePp(move) * (5 + mon.PpUps[i]) / 5)];
        if (source.Nature != source.StatAlignment)
            adjustments?.Add($"Su naturaleza pasa a ser {source.StatAlignment}, la que da su menta: la Generación 5 no tiene mentas.");
        mon.Nature = (int)source.StatAlignment;
        // The hack's growth curve can differ: the level stays, not the EXP.
        if (!source.IsEgg && LevelOf(mon) != source.CurrentLevel)
        {
            mon.Experience = Experience.GetEXP(source.CurrentLevel, (byte)Data.GrowthRate(species));
            adjustments?.Add($"Su EXP pasa a ser {mon.Experience}: {Game} da a {name} otra tasa de crecimiento y el nivel se mantiene en {source.CurrentLevel}.");
        }
        if (mon.IsShiny != source.IsShiny)
            mon.SetShiny(source.IsShiny);
        var ratio = Data.GenderRatio(species);
        if (ratio is 0 or 254 or 255 || source.Gender is not (0 or 1))
            mon.Gender = BoundlessBlack2EngineSession.GenderFromPid(mon.Pid, ratio);
        else if (BoundlessBlack2EngineSession.GenderFromPid(mon.Pid, ratio) != source.Gender)
            mon.SetGender(source.Gender, ratio);
        else
            mon.Gender = source.Gender;
        if (mon.Gender != source.Gender)
            adjustments?.Add($"{name} es {(mon.Gender == 2 ? "sin género" : mon.Gender == 1 ? "siempre hembra" : "siempre macho")} en {Game}.");
        if (mon.Pid != source.PID)
            adjustments?.Add($"Su PID se convierte en {mon.Pid:X8}, de modo que la Generación 5 lee el mismo espacio de habilidad, género y brillo.");
        mon.RefreshChecksum();
        return mon;
    }

    /// <summary>
    /// A Pokémon of no Generation 5 format in Black 2's record: what the formats share copied over, then
    /// what Generation 5 has no room for (a later origin, language, longer names, later features) fitted and
    /// told. Its ids are still national ones.
    /// </summary>
    [RequiresUnreferencedCode("Uses PKHeX's reflection-based property transfer.")]
    private static PK5 Fitted(PKM source, string? hack, int species, List<string>? adjustments)
    {
        var pk5 = new PK5();
        source.TransferPropertiesWithReflection(pk5);
        var notes = adjustments ?? [];

        if (hack is null && source.Generation is >= 3 and <= 5)
        {
            pk5.Version = source.Version; // its met place is Generation 5's own (or Poké Transfer's)
        }
        else
        {
            if (hack is null)
                notes.Add($"El juego de origen {GameInfo.GetVersionName(source.Version)} aún no existía en la Generación 5: registrado como Negro 2.");
            pk5.Version = GameVersion.B2;
            pk5.MetLocation = Locations.LinkTrade5;
            notes.Add("La ubicación de Met no tiene equivalente en la Generación 5: se registra como un comercio de enlace.");
            if (pk5.EggLocation != 0)
            {
                pk5.EggLocation = 0;
                notes.Add("La ubicación de los huevos no tiene equivalente en la Generación 5 y está borrada.");
            }
        }
        pk5.MetLevel = Math.Min(pk5.MetLevel, source.CurrentLevel);

        if (Language.GetAvailableGameLanguages(EntityContext.Gen5).Contains((byte)source.Language))
        {
            pk5.Language = source.Language;
        }
        else
        {
            pk5.Language = (int)LanguageID.English;
            notes.Add($"El idioma {(LanguageID)source.Language} no existía en la generación 5: registrado como inglés.");
        }
        pk5.OriginalTrainerName = source.OriginalTrainerName;
        if (pk5.OriginalTrainerName != source.OriginalTrainerName)
            notes.Add($"El nombre del entrenador '{source.OriginalTrainerName}' no se ajusta a los caracteres ni a la longitud de la Generación 5: almacenado como '{pk5.OriginalTrainerName}'.");
        pk5.IsNicknamed = source.IsNicknamed;
        pk5.Nickname = source.IsNicknamed ? source.Nickname : DefaultName(species, source.Species, pk5.Language);
        if (source.IsNicknamed && pk5.Nickname != source.Nickname)
            notes.Add($"El apodo '{source.Nickname}' no se ajusta a los caracteres ni a la longitud de la Generación 5: almacenado como '{pk5.Nickname}'.");
        pk5.CurrentFriendship = source.CurrentFriendship;
        if (source is IAppliedMarkings7 colored)
            for (var i = 0; i < pk5.MarkingCount; i++)
                pk5.SetMarking(i, colored.GetMarking(i) != MarkingColor.None);

        if (hack is not null) return pk5; // the carrier format's features were never this Pokémon's
        var kept = RibbonInfo.GetRibbonInfo(pk5).Where(Owned).Select(r => r.Name).ToHashSet();
        var dropped = RibbonInfo.GetRibbonInfo(source).Count(r => Owned(r) && !kept.Contains(r.Name));
        if (dropped > 0)
            notes.Add($"{(dropped == 1 ? "1 cinta" : $"{dropped} ribbons")} de juegos posteriores {(dropped == 1 ? "es" : "son")} eliminados: la generación 5 no almacena {(dropped == 1 ? "ello" : "ellos")}.");
        if (source is IHyperTrain { HyperTrainFlags: not 0 })
            notes.Add("Hyper Training no existe en la Generación 5: las estadísticas vuelven a los IV reales.");
        if (source is ITeraTypeReadOnly)
            notes.Add("Tera Type is dropped: Generation 5 has no Terastallization.");
        if (source is IGigantamax { CanGigantamax: true })
            notes.Add("Gigantamax Factor is dropped: Generation 5 has no Dynamax.");
        if (source is IAlphaReadOnly { IsAlpha: true })
            notes.Add("Alpha status is dropped: Generation 5 has no Alphas.");
        if ((source.RelearnMove1 | source.RelearnMove2 | source.RelearnMove3 | source.RelearnMove4) != 0)
            notes.Add("Los movimientos reaprendibles se eliminan: la Generación 5 no los almacena.");
        if (source is IMemoryOT { OriginalTrainerMemory: not 0 })
            notes.Add("Memories are dropped: Generation 5 does not store them.");
        return pk5;
    }

    private static bool Owned(RibbonInfo ribbon) => ribbon.HasRibbon || ribbon.RibbonCount > 0;

    /// <summary>The name an un-nicknamed Pokémon carries: in English the game's own; in another language
    /// that language's name when it fits the record's 10 characters (Black 2's for its species).</summary>
    private static string DefaultName(int species, int national, int language)
    {
        if (language != (int)LanguageID.English)
        {
            var name = national <= LastSpecies5
                ? SpeciesName.GetSpeciesNameGeneration((ushort)national, language, 5)
                : SpeciesName.GetSpeciesName((ushort)national, language);
            if (name.Length is > 0 and <= 10) return name;
        }
        return Data.GameName(species);
    }

    /// <summary>
    /// A Pokémon PKForge made for the hack in an official game, without what the hack lacks: the moves
    /// it does not have are forgotten and a held item it does not have is left behind, all told in
    /// <paramref name="notes"/>. Null, with the reason, when no move would be left.
    /// </summary>
    internal static PKM? FitMade(PKM made, List<string> notes, out string? refusal)
    {
        refusal = null;
        var strings = GameInfo.GetStrings("en");
        var name = Label(strings.specieslist, made.Species);
        (int Move, int Ups)[] known = [(made.Move1, made.Move1_PPUps), (made.Move2, made.Move2_PPUps), (made.Move3, made.Move3_PPUps), (made.Move4, made.Move4_PPUps)];
        var missing = known.Where(m => m.Move != 0 && !Data.IsKnownMove(m.Move)).Select(m => Label(strings.movelist, m.Move)).ToList();
        var lacksItem = made.HeldItem != 0 && Data.ItemFromNational(made.HeldItem) == 0;
        if (missing.Count == 0 && !lacksItem) return made;
        var kept = known.Where(m => m.Move != 0 && Data.IsKnownMove(m.Move)).ToList();
        if (kept.Count == 0)
        {
            refusal = $"{name} no conoce ningún movimiento que haya hecho {Game}.";
            return null;
        }
        var pk = made.Clone();
        if (missing.Count > 0)
        {
            while (kept.Count < 4) kept.Add((0, 0));
            pk.SetMoves([.. kept.Select(m => (ushort)m.Move)]);
            (pk.Move1_PPUps, pk.Move2_PPUps, pk.Move3_PPUps, pk.Move4_PPUps) = ((byte)kept[0].Ups, (byte)kept[1].Ups, (byte)kept[2].Ups, (byte)kept[3].Ups);
            notes.Add($"{name} no sabe {string.Join(", ", missing)}: {Game} no tiene {(missing.Count == 1 ? "ello" : "ellos")}.");
        }
        if (lacksItem)
        {
            notes.Add($"{name} no contiene nada: {Game} no tiene {ItemLabel(made)}.");
            pk.HeldItem = 0;
        }
        pk.RefreshChecksum();
        return pk;
    }

    private static string Label(IReadOnlyList<string> names, int id) => (uint)id < names.Count && names[id].Length > 0 ? names[id] : $"#{id}";

    private static string ItemLabel(PKM entity)
    {
        var items = GameInfo.Strings.GetItemStrings(entity.Context, entity.Version);
        return entity.HeldItem < items.Length && items[entity.HeldItem].Length > 0 ? items[entity.HeldItem] : $"objeto n.º {entity.HeldItem}";
    }

    private static HackMon Whole(BoundlessBlack2Mon mon)
    {
        var (form, traits) = LookOf(mon);
        var ability = Data.AbilityToNational(mon.Ability);
        var ups = mon.PpUps;
        return new HackMon
        {
            Game = BoundlessBlack2EngineSession.GameName,
            Species = Data.SpeciesName(mon.Species),
            National = Data.NationalIdOf(mon.Species),
            Form = form,
            Traits = traits,
            FormName = Data.FormName(mon.Species, mon.Form),
            Pid = mon.Pid,
            TrainerId = (uint)(mon.SecretId << 16 | mon.TrainerId),
            Nature = mon.Nature,
            Gender = mon.Gender,
            Shiny = mon.IsShiny,
            Nickname = mon.Nickname,
            MayBeNicknamed = mon.IsNicknamed,
            TrainerName = mon.OriginalTrainerName,
            TrainerGender = mon.OriginalTrainerGender,
            Language = mon.Language > 0 ? mon.Language : (int)LanguageID.English,
            Friendship = mon.Friendship,
            Ball = mon.Ball,
            Level = LevelOf(mon),
            Experience = mon.Experience,
            MetLevel = mon.MetLevel,
            IsEgg = mon.IsEgg,
            AbilitySlot = mon.HiddenAbility ? 2 : (int)(mon.Pid >> 16 & 1),
            Ability = ability,
            OwnAbility = ability == 0 && mon.Ability != 0 ? Data.AbilityName(mon.Ability) : null,
            Moves = [.. mon.Moves.Select((move, i) => new HackMove(move, Data.MoveName(move), ups[i])).Where(m => m.National != 0)],
            HeldItem = HeldItemId(mon),
            HeldItemName = mon.HeldItem == 0 ? null : Data.ItemName(mon.HeldItem),
            Ivs = mon.Ivs,
            Evs = mon.Evs,
        };
    }
}
