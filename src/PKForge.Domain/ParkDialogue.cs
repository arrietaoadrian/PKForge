namespace PKForge.Domain;

/// <summary>Everything the dialogue picker can know about a resident at the moment a line is requested.</summary>
public sealed record ParkDialogueContext(
    int Species,
    string Name,
    IReadOnlyList<int> Types,
    ParkEnvironmentId Environment,
    string Activity,
    string Mood,
    ParkPersonality Personality = ParkPersonality.Balanced,
    string Action = "Talk",
    string? NearbyPokemon = null);

/// <summary>A selected line and its stable identity. Store <see cref="Id"/> in recent history.</summary>
public sealed record ParkDialogue(string Id, string Text, string Source);

/// <summary>
/// Context-aware, data-driven dialogue picker. Callers retain a short list of returned IDs per resident;
/// the picker avoids them whenever another coherent line exists.
/// </summary>
public static class ParkDialogueGenerator
{
    private sealed record Line(string Id, string Text, int Species = 0, int Type = 0,
        ParkEnvironmentId? Environment = null, string? Activity = null, string? Mood = null,
        ParkPersonality Personality = ParkPersonality.Balanced, string? Action = null, int Weight = 1,
        string Source = "general");

    private static readonly Line[] Lines =
    [
        // Species signatures: deliberately behavioural rather than generic Pokédex exposition.
        S(25, "cheeks", "Las mejillas de {nombre} crujen suavemente cuando se inclina más cerca. Parece contento de que hayas venido.", action: "talk"),
        S(25, "race", "{name} zigzaguea a tu alrededor y luego mira hacia atrás con un inconfundible desafío de seguir el ritmo.", activity: "stroll"),
        S(25, "charge", "{nombre} presiona su cola contra la hierba. Pequeñas chispas corren entre las aspas como luciérnagas.", env: ParkEnvironmentId.Commons),
        S(1, "sunpatch", "{name} se instala donde la luz del sol llega a su bombilla y se estira lentamente y con satisfacción.", mood: "content"),
        S(1, "scent", "El bulbo en la espalda de {nombre} libera un aroma fresco a jardín. Las hojas cercanas también parecen animarse."),
        S(4, "flame", "{name} comprueba la llama de su cola y luego, con orgullo, la aleja de la hierba seca.", env: ParkEnvironmentId.EmberGrove),
        S(4, "toast", "{name} calienta cuidadosamente una baya, girándola una garra a la vez antes de ofrecértela.", action: "snack"),
        S(7, "shell", "{name} se esconde en su caparazón por un momento y luego se asoma con una sonrisa traviesa.", personality: ParkPersonality.Playful),
        S(7, "spray", "{name} dibuja un arco brillante sobre el lago y observa cómo caen las gotas.", env: ParkEnvironmentId.WaterfallLake),
        S(39, "song", "{nombre} tararea una pequeña melodía y espera expectante a que le des la siguiente nota.", action: "talk"),
        S(39, "nap", "Los ojos de {name} se caen a mitad de su propia canción. La nota final se convierte en un bostezo.", mood: "sleepy"),
        S(52, "treasure", "{name} presenta con orgullo la tapa de una botella que encontró. Aparentemente se trata de un tesoro de valor incalculable."),
        S(54, "headache", "{nombre} sostiene la cabeza, olvida por qué y luego se ilumina cuando te ve.", mood: "confused"),
        S(54, "float", "{nombre} está sentado a la orilla del agua, observando su reflejo con profunda concentración.", env: ParkEnvironmentId.WaterfallLake),
        S(94, "shadow", "La sonrisa de {nombre} aparece desde la sombra un segundo antes que el resto.", personality: ParkPersonality.Playful),
        S(94, "joke", "{name} hace una mueca ridícula detrás de {nearby} y luego desaparece antes de que puedan culparlo.", action: "play"),
        S(131, "ferry", "{nombre} flota felizmente sobre el agua, llevando a un {cercano} dormido sobre su espalda.", env: ParkEnvironmentId.WaterfallLake),
        S(133, "choice", "{name} estudia cada camino con ojos brillantes, como si cada uno pudiera conducir a una aventura diferente.", personality: ParkPersonality.Curious),
        S(133, "fur", "Una brisa agita el cuello de {nombre}. Se sacude dignamente y se sienta a tu lado.", env: ParkEnvironmentId.SkySummit),
        S(134, "dive", "{nombre} se sumerge en el agua y nada felizmente, su cuerpo se tambalea como si fuera a derretirse en el agua.", env: ParkEnvironmentId.WaterfallLake),
        S(143, "dream", "{nombre} sonríe mientras duerme. Lo que sea que esté soñando debe oler delicioso.", mood: "sleepy"),
        S(143, "snack", "{nombre} acepta el refrigerio con solemne gratitud e inmediatamente comprueba si hay otro.", action: "snack"),
        S(151, "dance", "{name} recorre el aire en un pequeño baile despreocupado, invitándote a olvidar el tiempo.", action: "play"),
        S(152, "leaf", "{name} inclina la hoja sobre su cabeza hacia el sol y luego te ofrece su zona de sombra.", env: ParkEnvironmentId.Commons),
        S(155, "warmth", "{nombre} se acurruca formando un pequeño y cálido círculo. Su espalda emite suficiente calor para resultar reconfortante.", action: "relax"),
        S(158, "chomp", "{name} chasquea juguetonamente cuando el agua salpica y luego parece encantado cuando el agua vuelve a salpicar.", env: ParkEnvironmentId.WaterfallLake),
        S(172, "spark", "{nombre} estornuda una pequeña chispa, se queda paralizado por la sorpresa y luego actúa como si fuera intencional."),
        S(196, "sun", "{nombre} está sentado perfectamente quieto bajo un rayo de sol, su cola bifurcada se balancea como un péndulo.", action: "relax"),
        S(197, "moon", "{name} elige la zona de sombra más profunda y observa el parque con ojos tranquilos y brillantes.", action: "relax"),
        S(232, "devices", "{name} golpea ligeramente tu dispositivo electrónico por curiosidad. Te preguntas si quiere jugar con él o entrar en él.", personality: ParkPersonality.Curious),
        S(282, "courtesy", "{nombre} te hace una elegante reverencia y luego comprueba en silencio que {cercano} también se sienta cómodo.", personality: ParkPersonality.Gentle),
        S(448, "aura", "{nombre} cierra los ojos. Por un momento, parece estar escuchando cada latido del corazón en el parque.", action: "talk"),
        S(448, "training", "{name} practica un paso preciso, luego otro, con cuidado de no molestar a nadie que esté cerca.", activity: "stroll"),
        S(461, "carving", "{name} parece estar tallando algo en un árbol cercano. Te preguntas qué podría estar escribiendo."),
        S(700, "ribbons", "Las antenas de {name} se enrollan suavemente alrededor de tu muñeca; Sigue una sensación cálida y tranquilizadora.", action: "talk"),
        S(727, "belt", "{name} se sienta en el suelo por un momento, teniendo cuidado de no quemar la hierba a su alrededor con su cinturón de llamas.", env: ParkEnvironmentId.Commons),
        S(778, "costume", "{name} se ajusta su disfraz torcido y espera muy quieto tu aprobación.", action: "talk"),
        S(778, "lonely", "{name} permanece cerca de {nearby}, fingiendo que simplemente eligió el mismo lugar.", mood: "lonely"),
        S(835, "ball", "Lanzas una pelota y {nombre} felizmente la recoge para ti, saltando chispas de la base de su cola mientras corre.", action: "play"),
        S(836, "zoomies", "{name} da vueltas por el parque emocionado. Te preguntas si alguna vez se cansará.", activity: "stroll"),
        S(906, "perfume", "{nombre} se lava la cara con una pata, dejando el aire ligeramente perfumado con flores."),
        S(909, "hotstep", "{nombre} marca un ritmo alegre; cada paso deja un brillo momentáneo.", action: "play"),
        S(912, "dance", "{name} convierte un charco en un escenario y termina su baile con una reverencia extravagante.", action: "play"),

        // Habitat and elemental observations.
        T(ParkType.Water, "water-ripple", "{name} sigue las ondas con paciente fascinación, tan cómodo como si el lago fuera su hogar.", ParkEnvironmentId.WaterfallLake),
        T(ParkType.Fire, "fire-stones", "{name} prueba cada piedra calentada por el sol antes de elegir la más acogedora.", ParkEnvironmentId.EmberGrove),
        T(ParkType.Grass, "grass-whisper", "Las hojas giran hacia {nombre} a medida que la brisa recorre los espacios comunes.", ParkEnvironmentId.Commons),
        T(ParkType.Flying, "flying-updraft", "{nombre} se abre de par en par al viento de la cumbre y se eleva sin un solo movimiento apresurado.", ParkEnvironmentId.SkySummit),
        T(ParkType.Ice, "ice-breath", "El aliento de {nombre} se convierte en niebla plateada en el aire fresco de la cumbre.", ParkEnvironmentId.SkySummit),
        T(ParkType.Electric, "electric-hum", "The grass around {name} hums with harmless static.", ParkEnvironmentId.Commons),
        T(ParkType.Ghost, "ghost-shadow", "La sombra de {nombre} deambula medio paso fuera de ritmo, aparentemente divirtiéndose."),
        T(ParkType.Psychic, "psychic-pebbles", "Unos cuantos guijarros orbitan a {nombre} mientras piensa y luego se asientan cuidadosamente donde comenzaron."),
        T(ParkType.Fairy, "fairy-glimmer", "Un suave resplandor sigue a {nombre}; se desvanece cada vez que lo miras directamente."),
        T(ParkType.Dragon, "dragon-watch", "{name} inspecciona el parque con la grave responsabilidad de un pequeño guardián."),
        T(ParkType.Dark, "dark-hide", "{name} encuentra un lugar con sombra desde donde se puede ver perfectamente las travesuras de los demás."),
        T(ParkType.Bug, "bug-flowers", "{name} inspecciona cada flor con la seriedad de un jardinero experto.", ParkEnvironmentId.Commons),
        T(ParkType.Rock, "rock-summit", "{name} leans into the mountain wind, utterly steady.", ParkEnvironmentId.SkySummit),

        // Actions, activities, moods and personalities combine with every species.
        C("action-talk-secret", "{nombre} se acerca como si compartiera un secreto importante. El significado no está claro, pero la confianza no.", action: "talk"),
        C("action-play-chase", "{name} se aleja, hace una pausa hasta que te das cuenta y luego comienza un entusiasta juego de persecución.", action: "play"),
        C("action-snack-share", "{name} guarda el último bocado, lo considera detenidamente y ofrece la mitad a {nearby}.", action: "snack"),
        C("action-relax-breathe", "{nombre} se sienta a tu lado. Durante un momento de tranquilidad, respiras al mismo ritmo pausado.", action: "relax"),
        C("action-relax-daydream", "{name} rests with you. It seems to be lost in a daydream.", action: "relax"),
        C("activity-stroll-trail", "{name} hace una pausa a mitad de su paseo para investigar un rastro de pequeñas huellas.", activity: "stroll"),
        C("activity-stroll-bump", "{name} no estaba prestando atención a dónde iba y chocó directamente contra ti.", activity: "stroll"),
        C("activity-water-listen", "{name} se queda quieto, escuchando las muchas voces escondidas en el agua en movimiento.", activity: "water"),
        C("activity-glide-cloud", "{name} se desliza a través de una nube y emerge brillando con niebla.", activity: "glid"),
        C("mood-happy", "{nombre} apenas puede contener su felicidad; Incluso quedarse quieto se convierte en un pequeño baile.", mood: "happy"),
        C("mood-curious", "{nombre} inclina la cabeza. Todo lo que hagas a continuación recibirá toda su atención.", mood: "curious"),
        C("mood-content", "{name} mira alrededor del parque y da un pequeño suspiro profundamente satisfecho.", mood: "content"),
        C("mood-tired", "{nombre} intenta ocultar un bostezo y luego decide que no hay razón para fingir.", mood: "tired"),
        C("personality-shy", "{name} observa desde una distancia cómoda. Cuando te sientas en silencio, se acerca un poco más.", personality: ParkPersonality.Shy),
        C("personality-proud", "{nombre} adopta su mejor pose y espera, no con impaciencia, pero sí definitivamente, la admiración.", personality: ParkPersonality.Proud),
        C("personality-playful", "{name} da vueltas detrás de ti y te toca el hombro desde el otro lado.", personality: ParkPersonality.Playful),
        C("personality-calm", "El bullicio del parque parece suavizarse ante la tranquila presencia de {nombre}.", personality: ParkPersonality.Calm),
        C("fallback-observe", "{name} pauses to watch the park's small comings and goings."),
        C("fallback-greeting", "{name} se da cuenta de ti y te ofrece un saludo a su manera inconfundible."),
        C("fallback-together", "{name} parece feliz simplemente de compartir esta parte del día contigo."),
        C("fallback-nearby", "{nombre} y {cercano} intercambian una mirada y luego regresan silenciosamente a sus respectivas aventuras.")
    ];

    public static ParkDialogue Generate(ParkDialogueContext context, IReadOnlyCollection<string>? recentIds = null, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var matches = Lines.Select(line => (line, score: Score(line, context)))
            .Where(x => x.score >= 0).ToArray();
        var unseen = recentIds is { Count: > 0 }
            ? matches.Where(x => !recentIds.Contains(x.line.Id)).ToArray()
            : matches;
        var pool = unseen.Length > 0 ? unseen : matches;
        var best = pool.Max(x => x.score);
        // Keep variety while preventing a generic line from beating strongly contextual material.
        var finalists = pool.Where(x => x.score >= best - 2).ToArray();
        var chosen = WeightedPick(finalists, random ?? Random.Shared).line;
        return new(chosen.Id, Render(chosen.Text, context), chosen.Source);
    }

    private static int Score(Line line, ParkDialogueContext c)
    {
        var score = 0;
        if (line.Species != 0) { if (line.Species != c.Species) return -1; score += 12; }
        if (line.Type != 0) { if (!c.Types.Contains(line.Type)) return -1; score += 5; }
        if (line.Environment is { } env) { if (env != c.Environment) return -1; score += 5; }
        if (line.Personality != ParkPersonality.Balanced) { if (line.Personality != c.Personality) return -1; score += 4; }
        if (line.Action is { } action) { if (!Contains(c.Action, action)) return -1; score += 4; }
        if (line.Activity is { } activity) { if (!Contains(c.Activity, activity)) return -1; score += 3; }
        if (line.Mood is { } mood) { if (!Contains(c.Mood, mood)) return -1; score += 3; }
        return score;
    }

    private static bool Contains(string value, string expected) => value.Contains(expected, StringComparison.OrdinalIgnoreCase);
    private static (Line line, int score) WeightedPick((Line line, int score)[] choices, Random random)
    {
        var total = choices.Sum(x => x.line.Weight);
        var roll = random.Next(total);
        foreach (var choice in choices)
            if ((roll -= choice.line.Weight) < 0) return choice;
        return choices[^1];
    }

    private static string Render(string template, ParkDialogueContext c)
    {
        var nearby = string.IsNullOrWhiteSpace(c.NearbyPokemon) ? "another Pokémon" : c.NearbyPokemon;
        return template.Replace("{name}", c.Name, StringComparison.Ordinal)
            .Replace("{nearby}", nearby, StringComparison.Ordinal);
    }

    private static Line S(int species, string id, string text, ParkEnvironmentId? env = null,
        string? activity = null, string? mood = null, ParkPersonality personality = ParkPersonality.Balanced, string? action = null)
        => new($"species-{species}-{id}", text, Species: species, Environment: env, Activity: activity,
            Mood: mood, Personality: personality, Action: action, Source: "species");
    private static Line T(int type, string id, string text, ParkEnvironmentId? env = null)
        => new($"type-{type}-{id}", text, Type: type, Environment: env, Source: "type/habitat");
    private static Line C(string id, string text, string? activity = null, string? mood = null,
        ParkPersonality personality = ParkPersonality.Balanced, string? action = null)
        => new(id, text, Activity: activity, Mood: mood, Personality: personality, Action: action, Source: "context");
}
