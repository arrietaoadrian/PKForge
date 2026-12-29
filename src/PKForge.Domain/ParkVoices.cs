namespace PKForge.Domain;

/// <summary>
/// How the martial artists of the park speak, family by family, when they train you: Machamp
/// counts reps, Hitmonlee lives for kicks, Lucario reads your aura, Primeape takes everything
/// personally, Hariyama wants a proper sumo stance, Conkeldurr talks about beams… Lines rotate
/// per resident so the same one does not come back twice in a row.
/// </summary>
public static class ParkVoices
{
    /// <summary>What a master says before, during and after a sparring session. {0} is its name,
    /// {1} the player's best so far.</summary>
    public sealed record Dojo(string[] Intro, string[] Feint, string[] Perfect, string[] Good, string[] Poor, string[] Talk);

    private static readonly Dojo Machop = new(
        ["{0} hace crujir los nudillos. \"Ocho strikes. Bloqueadlos a todos y podremos hablar de entrenamiento real\".",
         "{0} estira todos los músculos que tiene, lo que lleva un tiempo. Luego te señala: tu turno.",
         "{0} te entrega un peso imaginario. Recibes el mensaje: el calentamiento ha terminado."],
        ["{0} finta y se ríe. La fuerza no es nada sin paciencia."],
        ["{0} te levanta del suelo en un abrazo de oso. ¡Una sesión perfecta! Parece realmente orgulloso."],
        ["{0} asiente lentamente. Buena forma. Mañana a la misma hora, pasado mañana y pasado mañana."],
        ["{0} suspira. Te muestra cómo levantarte de nuevo, muy lentamente, como si fueras un Machop en su primer día."],
        ["{0} está haciendo flexiones. No para de hablar, sino que te los cuenta en voz alta.",
         "{0} se ofrece a llevarte por el parque. Para entrenamiento. El tuyo o el suyo, no está claro.",
         "{0} se flexiona, luego mira tus brazos y luego se flexiona de nuevo, amablemente."]);

    private static readonly Dojo Kicker = new(
        ["{0} rebota sobre sus dedos de los pies. \"Cuida los pies, no los ojos\".",
         "{0} dibuja un círculo en la tierra con un pie. Te quedas dentro, ataca desde fuera."],
        ["{0} detiene su patada a unos centímetros de tu nariz. ¡Demasiado pronto!"],
        ["{0} hace una profunda reverencia. Nadie ha bloqueado todas sus patadas desde hace mucho tiempo."],
        ["{0} te muestra el pulgar hacia arriba con el pie. Eso es un cumplido, viniendo de ahí."],
        ["{0} te muestra la patada nuevamente en cámara lenta. Luego más rápido. Entonces te golpean de todos modos."],
        ["{0} está pateando una hoja en el aire, una y otra vez. Nunca falla.",
         "{0} te dice, sin palabras, que las manos están sobrevaloradas."]);

    private static readonly Dojo Aura = new(
        ["{0} cierra los ojos. Puede sentir hacia dónde se moverá antes de hacerlo. \"De nuevo.\"",
         "{0} lee tu aura. Parece un poco preocupado por tu postura."],
        ["{0} ni siquiera se mueve. Tus nervios te delataron."],
        ["{0} abre los ojos, sorprendido. Tu aura estaba perfectamente tranquila. Se inclina ante ti como a un igual."],
        ["{0} sonríe. Tu aura está más estable que la última vez."],
        ["{0} coloca una pata en tu pecho. Primero respira y luego bloquea."],
        ["{0} medita junto al lago. Cuando te sientas, se mueve para hacer espacio.",
         "{0} siente algo sobre ti hoy. No dice qué. Simplemente te hace compañía."]);

    private static readonly Dojo Rage = new(
        ["{0} ya está furioso. Aún no has hecho nada.",
         "{0} pisotea el suelo. Toma esta sesión de entrenamiento de manera muy, muy personal."],
        ["{0} finge un puñetazo y grita. Te estremeces. Está encantado."],
        ["{0} se queda sin palabras de rabia. Bloqueaste todo. Exige una revancha inmediata."],
        ["{0} gruñe. Eso podría ser respeto. Es difícil saberlo."],
        ["{0} no puede creer lo malo que fue. Está enojado por ti."],
        ["{0} está enojado con las nubes hoy. Nada personal.",
         "{0} te mira fijamente, luego a un árbol y luego a ti otra vez. Te permite quedarte."]);

    private static readonly Dojo Sumo = new(
        ["{0} golpea un pie, luego el otro y luego aplaude. Un buen comienzo de sumo.",
         "{0} baja las caderas y espera. No se moverá hasta que adoptes la postura correcta."],
        ["{0} apenas se movió y saltaste. Estable, firme."],
        ["{0} se golpea la barriga de alegría. ¡Te mantuviste firme en todo momento!"],
        ["{0} asiente. No te sacaron del ring ni una sola vez. Casi."],
        ["{0} te empuja suavemente con una mano. Te ayuda a respaldar al otro."],
        ["{0} está comiendo un almuerzo muy abundante. El entrenamiento comienza después.",
         "{0} intenta enseñarte el ritual de estampar. El suelo tiembla. Tu no."]);

    private static readonly Dojo Builder = new(
        ["{0} deja caer su rayo con un ruido sordo. \"Bloquea como si estuvieras sosteniendo una pared\".",
         "{0} apunta a su pilar y luego a ti. Tú eres el pilar hoy."],
        ["{0} se balancea, se detiene, sonríe. Un buen constructor mide el doble."],
        ["{0} golpea su pilar contra el suelo para celebrarlo. ¡Roca sólida!"],
        ["{0} asiente. Serías una viga de soporte decente."],
        ["{0} te mira como una pared que necesita otra capa de cemento."],
        ["{0} está cargando algo pesado por el parque sin ningún motivo claro. Parece muy feliz.",
         "{0} te pide que mantengas el haz por un segundo. Es mucho más pesado de lo que parece."]);

    private static readonly Dojo Judo = new(
        ["{0} se aprieta el cinturón. \"El respeto primero. Luego peleamos\". Se inclina. Te inclinas hacia atrás.",
         "{0} hace una reverencia, muy correctamente. Espera lo mismo de ti."],
        ["{0} te agarra de la manga y te suelta. Una lección sobre la atención."],
        ["{0} se inclina más profundamente que nunca. Una sesión limpia, de principio a fin."],
        ["{0} reverencias. Correcto. Espacio para crecer."],
        ["{0} vuelve a atar su cinturón y luego vuelve a atar el tuyo. Volverás."],
        ["{0} está atando y volviendo a atar su cinturón hasta que el nudo quede perfecto.",
         "{0} te saluda desde el otro lado del parque. Te sientes obligado a retroceder."]);

    private static readonly Dojo Graceful = new(
        ["{0} fluye de una postura a otra como el agua. \"Sígueme.\"",
         "{0} gira una vez y se detiene, perfectamente quieto. No viste mover sus patas."],
        ["El golpe de {0} fue un paso de baile. Te enamoraste de ello."],
        ["{0} aplaude con sus mangas largas. ¡Trabajo elegante!"],
        ["{0} inclina la cabeza con aprobación. Estás empezando a fluir."],
        ["{0} suspira por tu juego de pies y luego lo muestra de nuevo, maravillosamente."],
        ["{0} practica un combo tan rápido que las mangas crujen como látigos.",
         "{0} le enseña a una hoja que cae una lección sobre el equilibrio."]);

    private static readonly Dojo Delinquent = new(
        ["{0} mastica su hoja y te mira entrecerrando los ojos. \"¿Estás seguro de esto?\"",
         "{0} rueda los hombros y sonríe. Ha estado esperando que alguien lo intente."],
        ["{0} te engaña y se ríe disimuladamente."],
        ["{0} deja caer su hoja en estado de shock. Luego lo vuelve a levantar, fingiendo que fue a propósito. Respeto."],
        ["{0} se encoge de hombros. No está mal para ti."],
        ["{0} te da una palmadita en la cabeza. Condescendientemente."],
        ["{0} se apoya en la estatua como si fuera el dueño del parque.",
         "{0} te permite saber, con un vistazo, que este es tu lugar."]);

    private static readonly Dojo Showboat = new(
        ["{0} se sube al pedestal de la estatua y posa para una multitud invisible. Luego salta hacia ti.",
         "{0} te señala a ti, luego al cielo y luego a ti nuevamente. ¡El partido está en marcha!"],
        ["{0} hace una finta y se gira hacia la multitud. No hay nadie allí. Se inclina de todos modos."],
        ["{0} levanta el brazo como un campeón. La multitud (también invisible) se vuelve loca."],
        ["{0} te choca los cinco en el aire."],
        ["{0} te fija, cuenta hasta tres y celebra durante mucho, mucho tiempo."],
        ["{0} practica su entrada. De nuevo. Y otra vez.",
         "{0} sale volando del techo de la cabina con una prensa voladora. Al aterrizaje le vendría bien trabajar."]);

    private static readonly Dojo Master = new(
        ["{0} desenrolla un pergamino antiguo y te estudia. \"La torre enseña paciencia. Empieza\".",
         "{0} se encuentra en una postura más antigua que el parque. Tú eres el estudiante de hoy."],
        ["{0} no atacó. Quería ver qué harías."],
        ["{0} enrolla su pergamino y hace una reverencia. Estás listo para la siguiente lección."],
        ["{0} asiente una vez. Se nota la disciplina."],
        ["{0} te sienta para una larga charla sobre la concentración."],
        ["{0} está leyendo su pergamino debajo de un árbol. Lee la misma línea durante una hora.",
         "{0} te dice, sin decir palabra, que la formación es un camino y no un lugar."]);

    private static readonly Dojo Generic = new(
        ["{0} adopta una postura de lucha y te saluda con la cabeza. \"Muéstrame lo que tienes\".",
         "{0} quiere entrenar contigo. Lo quiere mucho."],
        ["{0} finta. Entendido."],
        ["{0} está impresionado. ¡Cada golpe, bloqueado!"],
        ["{0} asiente. Estás mejorando."],
        ["{0} niega con la cabeza y te muestra los conceptos básicos nuevamente."],
        ["{0} está practicando sus movimientos muy en serio.",
         "{0} desafía a un árbol a duelo. El árbol pierde."]);

    public static Dojo For(int species) => species switch
    {
        66 or 67 or 68 => Machop,
        106 or 107 or 236 or 237 => Kicker,
        447 or 448 => Aura,
        56 or 57 or 979 => Rage,
        296 or 297 => Sumo,
        532 or 533 or 534 => Builder,
        538 or 539 => Judo,
        619 or 620 or 307 or 308 => Graceful,
        674 or 675 or 559 or 560 => Delinquent,
        701 => Showboat,
        891 or 892 => Master,
        _ => Generic
    };

    /// <summary>The line at that turn of the rotation, with the name filled in.</summary>
    public static string Line(string[] lines, int turn, string name, int best = 0) =>
        string.Format(lines[((turn % lines.Length) + lines.Length) % lines.Length], name, best);
}
