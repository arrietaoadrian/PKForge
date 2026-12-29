namespace PKForge.Domain;

/// <summary>
/// What a resident says (or does) when you talk to it, from what it is: its types, the time of
/// day, the weather, how hungry or tired it is, and how close you two are. Every line has an id
/// so a resident does not say the same thing again soon.
/// </summary>
public static class ParkTalk
{
    public sealed record Line(string Id, string Text);

    private static readonly Dictionary<int, string[]> ByType = new()
    {
        [ParkType.Normal] =
        [
            "{0} huele muy bien tus zapatos y luego decide que puedes quedarte.",
            "{0} se sienta en tu pie para que no puedas salir sin que se dé cuenta.",
            "{0} te trae un palo. No está claro qué se supone que debes hacer con él, pero espera.",
            "{0} bosteza, se estira y se apoya en tu pierna como si fuera un mueble.",
            "{0} te cuenta una larga historia en su propio idioma. Asientes en los momentos adecuados.",
        ],
        [ParkType.Fire] =
        [
            "{0} sostiene su lado cálido hacia tus manos. Hasta ahora no sabías que tenían frío.",
            "{0} deja escapar una pequeña bocanada de humo y parece muy orgulloso de ello.",
            "{0} hoy se mantiene alejado del lago, por si acaso.",
            "{0} brilla un poco más cuando dices su nombre.",
            "{0} calienta una piedra para que la guardes en tu bolsillo.",
        ],
        [ParkType.Water] =
        [
            "{0} te arroja un poco de agua en las botas y luego parece inocente.",
            "{0} todavía está goteando del lago y quiere un abrazo de todos modos.",
            "{0} sopla una burbuja que flota y explota en tu nariz.",
            "{0} te muestra una piedra lisa que encontró en el fondo del lago.",
            "{0} se sacude justo a tu lado. A propósito, esta vez.",
        ],
        [ParkType.Grass] =
        [
            "{0} gira hacia el sol y cierra los ojos. Hablar puede esperar.",
            "{0} huele a hierba recién cortada y está muy contento con ello.",
            "{0} te ofrece una hoja. Le parece importante que lo conserves.",
            "{0} cruje suavemente cuando te sientas a su lado. Esa es su forma de tararear.",
            "{0} tiene una mariquita durmiendo boca abajo y no se moverá hasta que despierte.",
        ],
        [ParkType.Electric] =
        [
            "Se te ponen los pelos de punta cuando {0} se acerca. Eso le resulta gracioso.",
            "El pelaje de {0} cruje. La batería de su teléfono aumenta un pequeño porcentaje.",
            "{0} brilla un poco cuando está emocionado y está muy emocionado de verte.",
            "{0} toca su nariz con la tuya. Estático. Ambos saltan.",
            "{0} zumba como un cable eléctrico en una noche tranquila.",
        ],
        [ParkType.Ice] =
        [
            "{0} exhala una pequeña nube de escarcha y dibuja un copo de nieve en ella.",
            "{0} se apoya contra ti y tiemblas. No se da cuenta.",
            "{0} se desliza sobre un trozo de hierba congelada que no estaba congelada hace un segundo.",
            "{0} te ofrece una bola de nieve perfectamente redonda. Tirarlo sería de mala educación.",
        ],
        [ParkType.Fighting] =
        [
            "{0} golpea el aire a un ritmo constante mientras hablas. Es escuchar, principalmente.",
            "{0} mira tu postura y la arregla sin preguntar.",
        ],
        [ParkType.Poison] =
        [
            "{0} mantiene una distancia educada, por tu bien.",
            "{0} supura un poco cuando está feliz. Es muy feliz de verte.",
            "{0} te ofrece algo de comer. Decides decir que no, gracias.",
            "{0} huele a algo que no puedes ubicar. Está orgulloso de ese olor.",
        ],
        [ParkType.Ground] =
        [
            "{0} ha vuelto a rodar por el suelo y quiere que lo sepas.",
            "{0} cava un pequeño agujero, lo inspecciona y lo vuelve a rellenar.",
            "{0} golpea el suelo. En algún lugar, un Diglett asoma la cabeza para quejarse.",
            "{0} deja una huella perfecta en el barro junto a tu huella.",
        ],
        [ParkType.Flying] =
        [
            "{0} da una vuelta sobre tu cabeza y aterriza justo en tu hombro.",
            "{0} arregla una pluma hasta que queda perfecta y luego te la regala.",
            "{0} extiende sus alas para mostrarte lo grande que es ahora.",
            "{0} apunta a una nube y luego a sí mismo. Quiere subir allí.",
        ],
        [ParkType.Psychic] =
        [
            "{0} responde a la pregunta que estabas a punto de hacer. Olvidas lo que era.",
            "{0} mira fijamente un lugar detrás de ti durante mucho tiempo. No te das la vuelta.",
            "{0} te acerca una baya flotando sin tocarla.",
            "{0} ya sabía que vendrías. Te salvó un lugar.",
        ],
        [ParkType.Bug] =
        [
            "{0} ha recogido siete hojas hoy y quiere que las veas todas.",
            "{0} zumba alrededor de tu cabeza dos veces antes de posarse en tu manga.",
            "{0} teje un hilo entre dos briznas de hierba. Es un puente. Para hormigas.",
            "{0} chirría con una frecuencia que sólo él y los demás tipos de errores pueden oír.",
        ],
        [ParkType.Rock] =
        [
            "{0} se sienta perfectamente quieto. ¿Está dormido? Es difícil saberlo con piedras.",
            "{0} te permite tocarlo. Suena hueco. Parece ofendido.",
            "{0} ha encontrado una piedra cálida y agradable y se tumba sobre ella. Piedras juntas.",
            "{0} rueda un corto trecho hacia ti. Ese es un gran gesto para ello.",
        ],
        [ParkType.Ghost] =
        [
            "{0} estuvo detrás de ti todo este tiempo. Aún saltas.",
            "{0} hace que tu sombra te salude. Tu mano real no se movió.",
            "{0} se vuelve medio invisible y luego se ríe de tu cara.",
            "{0} flota a través de la pared de la cabina y regresa, solo para demostrar que puede hacerlo.",
            "{0} susurra algo. No lo entendiste. Quizás eso sea lo mejor.",
        ],
        [ParkType.Dragon] =
        [
            "{0} baja la cabeza para que le puedas acariciar, pero sólo una vez. Tiene reputación.",
            "{0} deja escapar un pequeño rugido hacia el cielo y luego te mira para comprobar que quedaste impresionado.",
            "{0} guarda el trozo de hierba donde dormía como un tesoro.",
            "{0} ha decidido que ahora formas parte de su tesoro.",
        ],
        [ParkType.Dark] =
        [
            "{0} te observa desde la sombra de la estatua y solo sale cuando apartas la mirada.",
            "{0} sacó algo de tu bolsillo. Te lo devuelve cuando lo notas. Principalmente.",
            "{0} sonríe de una manera que te hace revisar tus bolsillos.",
            "{0} finge que no le importa que hayas venido. Su cola dice lo contrario.",
        ],
        [ParkType.Steel] =
        [
            "{0} se ha pulido hasta que puedes ver tu reflejo. Espera elogios.",
            "{0} tintinea cuando camina y está muy contento con el sonido.",
            "{0} es frío al tacto y cálido en todos los demás sentidos.",
            "{0} hace guardia a tu lado, muy en serio, sin ningún motivo.",
        ],
        [ParkType.Fairy] =
        [
            "{0} deja un rastro de pequeños destellos por donde camina.",
            "{0} se pone una flor detrás de la oreja y da un paso atrás para admirar su trabajo.",
            "{0} gira una vez, sólo porque estás mirando.",
            "{0} huele levemente a dulces. Te da hambre simplemente parado ahí.",
        ],
    };

    // Families with a voice of their own, beyond their types.
    private static readonly (string Key, int[] Species, string[] Lines)[] ByFamily =
    [
        ("eevee", [133, 134, 135, 136, 196, 197, 470, 471, 700],
        [
            "{0} inclina la cabeza y pregunta, de alguna manera, en qué crees que debería evolucionar. Luego decide que se quiere tal como es.",
            "{0} vigila las otras evoluciones de Eevee en el parque, como si fuera una gran reunión familiar.",
            "{0} huele tu bolso en busca de piedras. Siente curiosidad por todos ellos y no teme a ninguno.",
        ]),
        ("charmander", [4, 5, 6],
        [
            "{0} comprueba que la llama de su cola arde intensamente y luego te lo muestra, solo para estar seguro.",
            "{0} mantiene su cola muy por encima de la hierba mojada. Siempre.",
            "{0} suelta una pequeña brasa cuando se ríe.",
        ]),
        ("squirtle", [7, 8, 9],
        [
            "{0} se pone unas gafas de sol imaginarias y asiente con frialdad.",
            "{0} se mete en su caparazón y luego sale para ver si tenías miedo.",
            "{0} rocía un arco perfecto de agua sobre tu cabeza y hacia el lago.",
        ]),
        ("bulbasaur", [1, 2, 3],
        [
            "{0} te permite oler el cogollo que tiene en la parte posterior. Huele a lluvia sobre tierra cálida.",
            "{0} extiende sus enredaderas para saludarte tocando el hombro.",
            "{0} está tomando el sol con tanta intensidad que no quiere moverse.",
        ]),
        ("dragon", [147, 148, 149, 371, 372, 373, 443, 444, 445, 610, 611, 612, 633, 634, 635, 704, 705, 706, 782, 783, 784, 885, 886, 887, 996, 997, 998],
        [
            "{0} baja su gran cabeza a tu nivel. Para un dragón, eso es una señal de verdadero respeto.",
            "{0} te dice, sin palabras, que un día te volará por encima de las nubes.",
            "{0} se acurruca a tu alrededor como si fueras algo que valga la pena proteger.",
        ]),
        ("ralts", [280, 281, 282, 475],
        [
            "{0} siente lo que tú sientes antes de decir una palabra. Hoy parece feliz.",
            "{0} se balancea al ritmo de tu estado de ánimo. No sabías que tenías uno.",
            "{0} se para un poco frente a ti, como si estuviera listo para protegerte.",
        ]),
        ("ghostly", [200, 429, 355, 356, 477, 607, 608, 609, 708, 709],
        [
            "{0} se acerca y el aire se vuelve frío y de alguna manera resulta reconfortante.",
            "{0} tararea una canción que nadie ha cantado en cien años.",
            "La pequeña llama de {0} parpadea cuando te ríes.",
        ]),
        ("abra", [63, 64, 65],
        [
            "{0} te teletransporta un paso hacia la izquierda cada vez que te acercas. Probablemente sea un juego.",
            "{0} dobla una cuchara, la endereza y te la devuelve como nueva.",
            "{0} está dormido y despierto al mismo tiempo. No preguntes cómo.",
        ]),
        ("rock", [74, 75, 76, 95, 208],
        [
            "{0} deja escapar un ruido sordo. Está riendo, en lo más profundo de la tierra.",
            "{0} ha crecido un poco desde la última vez que lo comprobaste. El rock crece lentamente, pero crece.",
        ]),
        ("legend", [144, 145, 146, 150, 151, 243, 244, 245, 249, 250, 377, 378, 379, 380, 381, 382, 383, 384, 385, 386, 480, 481, 482, 483, 484, 487, 488, 491, 492, 493, 638, 639, 640, 643, 644, 646, 716, 717, 718, 791, 792, 800, 888, 889, 890],
        [
            "{0} te mira con ojos más viejos que el parque. Por un momento el viento cesa.",
            "{0} te permite pararte junto a él. Eso es más de lo que la mayoría de la gente jamás obtiene.",
            "{0} parece estar escuchando algo muy lejano.",
        ]),
        ("troll", [92, 93, 94, 302, 570, 571, 198, 430, 215, 461, 509, 510, 859, 860, 861, 674, 675, 261, 262],
        [
            "{0} te sonríe. Tienes la sensación de que ha hecho algo y que pronto lo descubrirás.",
            "{0} sostiene una baya que claramente no recogió ella misma.",
            "{0} parece inocente. Demasiado inocente.",
            "{0} señala a otro residente y se ríe. Decides no preguntar.",
        ]),
        ("lapras", [131],
        [
            "{0} canta una canción lenta desde el otro lado del mar. Todos los que están cerca del lago se detienen a escuchar.",
            "{0} te ofrece un paseo alrededor del lago. Es un viaje corto, pero lleva su tiempo.",
        ]),
        ("gyarados", [130],
        [
            "{0} te mira fijamente. Entonces recuerda que lo conocías como Magikarp y mira hacia otro lado primero.",
            "{0} ruge al cielo. Nada en particular lo hizo enojar. Así es como se saluda.",
        ]),
    ];

    private static readonly Dictionary<ParkDayPhase, string[]> ByPhase = new()
    {
        [ParkDayPhase.Morning] = ["{0} bosteza enormemente. Las mañanas no son lo suyo.", "{0} está lleno de energía esta mañana y quiere mostrártelo todo."],
        [ParkDayPhase.Evening] = ["{0} observa cómo el cielo se vuelve naranja contigo.", "{0} está terminando el día, lento y suave."],
        [ParkDayPhase.Night] = ["{0} parpadea hacia ti adormilado. ¿Qué haces despierta tan tarde?", "{0} mira las estrellas, luego a ti y luego otra vez a las estrellas."],
    };

    private static readonly Dictionary<ParkWeather, string[]> ByWeather = new()
    {
        [ParkWeather.Rain] = ["{0} se sacude la lluvia de la cabeza y se arrastra debajo de tu brazo.", "{0} observa las gotas de lluvia caer en el lago, una por una."],
        [ParkWeather.Storm] = ["{0} se estremece ante el trueno y se queda muy cerca de ti.", "{0} cuenta los segundos entre el destello y el boom."],
        [ParkWeather.Cloudy] = ["{0} mira el cielo gris y suspira. Quería sol."],
        [ParkWeather.Sunny] = ["{0} está caliente por estar tumbado al sol y huele a verano."],
    };

    private static string[] Close =>
    [
        "{0} corre hacia ti en el momento en que te ve.",
        "{0} apoya su cabeza contra ti y cierra los ojos. Confía completamente en ti.",
        "{0} te ha estado esperando junto al camino. Hace como si no fuera así.",
    ];

    private static string[] Wary =>
    [
        "{0} mantiene la distancia y te observa atentamente.",
        "{0} te deja hablar, pero no se acerca. Aún no.",
    ];

    /// <summary>Every line that fits right now, with ids for not repeating. The species' own
    /// lines and needs running out come first.</summary>
    public static IReadOnlyList<Line> For(ParkLifeResident resident, ParkCareState care, ParkDayPhase phase, ParkWeather weather, int turn)
    {
        var name = resident.Name;
        var lines = new List<Line>();
        void From(string key, IEnumerable<string> texts)
        {
            var index = 0;
            foreach (var text in texts) lines.Add(new($"{key}{index++}", string.Format(text, name)));
        }
        if (ParkLore.TalkLine(resident.Species, name, turn) is { } own) lines.Add(new($"species{resident.Species}-{turn % 2}", own));
        if (resident.Types.Contains(ParkType.Fighting)) From("dojo", ParkVoices.For(resident.Species).Talk.Select(t => t.Replace("{0}", "{0}")));
        if (care.Hunger < ParkCare.Low) From("hungry", [$"El estómago de {{0}} gruñe. Te mira, luego a tu bolso y luego a ti otra vez."]);
        if (care.Energy < ParkCare.Low) From("tired", ["{0} apenas puede mantener los ojos abiertos. Se apoya en ti y comienza a quedarse dormido."]);
        if (care.Social < ParkCare.Low) From("lonely", ["{0} se anima cuando vienes. Últimamente ha estado mucho solo."]);
        if (care.Fun < ParkCare.Low) From("bored", ["{0} suspira dramáticamente. No hay nada que hacer. Nada en absoluto."]);
        foreach (var (key, species, family) in ByFamily)
            if (species.Contains(resident.Species)) From($"family{key}-", family);
        foreach (var type in resident.Types)
            if (ByType.TryGetValue(type, out var typed)) From($"type{type}-", typed);
        if (ByPhase.TryGetValue(phase, out var timed)) From($"phase{phase}-", timed);
        if (ByWeather.TryGetValue(weather, out var wet)) From($"weather{weather}-", wet);
        if (care.Bond >= 60) From("close", Close);
        else if (care.Bond < 15) From("wary", Wary);
        return lines;
    }

    /// <summary>Picks a line it has not said lately: needs first, then its species, then the rest by turn.</summary>
    public static Line Pick(IReadOnlyList<Line> lines, IReadOnlyCollection<string> recent, int turn)
    {
        var fresh = lines.Where(l => !recent.Contains(l.Id)).ToList();
        if (fresh.Count == 0) fresh = lines.ToList();
        var urgent = fresh.FirstOrDefault(l => l.Id.StartsWith("hungry") || l.Id.StartsWith("tired"));
        if (urgent is not null) return urgent;
        // Its own species' and family's lines come up more than the general ones.
        var own = fresh.FirstOrDefault(l => l.Id.StartsWith("species") || l.Id.StartsWith("family") || l.Id.StartsWith("dojo"));
        if (own is not null && turn % 2 == 0) return own;
        return fresh[((turn % fresh.Count) + fresh.Count) % fresh.Count];
    }
}
