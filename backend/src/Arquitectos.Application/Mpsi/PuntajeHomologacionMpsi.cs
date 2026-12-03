using System.Globalization;
using System.Text.Json;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record ConfiguracionMatching(
    decimal PesoTexto = 0.4m,
    decimal PesoAtributo = 0.6m,
    decimal PesoTokenSet = 0.6m,
    decimal PesoTokenSort = 0.4m,
    decimal UmbralAlto = 95m,
    decimal UmbralRevision = 75m,
    int MaxCandidatos = 3,
    int MaxAlmacenados = 10);

public sealed record ExplicacionPar(
    decimal TextScore,
    decimal? AttributeScore,
    string CriticalCompatibility,
    IReadOnlyList<object> PresentationDiffs,
    IReadOnlyList<object> Matched,
    IReadOnlyList<object> Missing,
    IReadOnlyList<object> Conflicts,
    string SuggestedRelation,
    string Reason,
    IReadOnlyList<string> RulesApplied,
    bool StrongIdMatch);

public sealed record ResultadoPuntaje(
    decimal TextScore,
    decimal? AttributeScore,
    decimal FinalScore,
    CriticalCompatibility Critico,
    PairCompatibility Par,
    SuggestedRelation Sugerida,
    ConfidenceBand Banda,
    bool IdentificadorFuerte,
    string? AdvertenciaIdentificador,
    ExplicacionPar Explicacion);

public static class PuntajeHomologacionMpsi
{
    public const string SinAtributosEvaluables = "NO_EVALUABLE_ATTRIBUTES";

    public static decimal TextScore(string izquierda, string derecha, ConfiguracionMatching configuracion)
    {
        var tokensA = Tokens(izquierda);
        var tokensB = Tokens(derecha);
        var conjunto = TokenSetRatio(tokensA, tokensB);
        var orden = TokenSortRatio(tokensA, tokensB);
        var valor = configuracion.PesoTokenSet * conjunto + configuracion.PesoTokenSort * orden;
        return Math.Round(valor, 2, MidpointRounding.AwayFromZero);
    }

    public static ResultadoPuntaje Calcular(
        LadoHomologacion izquierda,
        LadoHomologacion derecha,
        string textoIzquierda,
        string textoDerecha,
        ConfiguracionMatching configuracion,
        bool identificadorFuerte,
        string? advertenciaIdentificador)
    {
        var texto = TextScore(textoIzquierda, textoDerecha, configuracion);
        var reglas = MappingRules.ValidatePairCompatibility(izquierda, derecha);
        var (numerador, denominador, critico, matched, missing, conflicts, presentacion, aplicadas) = Recorrer(izquierda, derecha);
        decimal? atributo = null;
        decimal final;
        var razones = new List<string>();
        if (denominador == 0)
        {
            critico = CriticalCompatibility.Unknown;
            final = Math.Min(texto, 74m);
            razones.Add(SinAtributosEvaluables);
        }
        else
        {
            atributo = Math.Round(100m * numerador / denominador, 2, MidpointRounding.AwayFromZero);
            final = Math.Round(configuracion.PesoTexto * texto + configuracion.PesoAtributo * atributo.Value, 2, MidpointRounding.AwayFromZero);
            if (critico == CriticalCompatibility.Conflict)
            {
                final = Math.Min(final, 74m);
            }
            else if (critico == CriticalCompatibility.Unknown)
            {
                final = Math.Min(final, 94m);
            }
        }

        var sugerida = Sugerir(critico, reglas.Compatibility);
        var banda = Banda(final, configuracion, identificadorFuerte, reglas.Compatibility);
        if (identificadorFuerte && reglas.Compatibility == PairCompatibility.Conflict)
        {
            banda = ConfidenceBand.Review;
            razones.Add(advertenciaIdentificador ?? IdentificadoresFuertesMpsi.ContradiccionIdentificador);
        }

        if (sugerida == SuggestedRelation.Exact)
        {
            razones.Add("Coinciden los atributos de identidad evaluables.");
        }
        else if (presentacion.Count > 0)
        {
            razones.Add("Difiere la presentación.");
        }

        var explicacion = new ExplicacionPar(
            texto,
            atributo,
            critico.ToString(),
            presentacion,
            matched,
            missing,
            conflicts,
            sugerida.ToString(),
            string.Join(' ', razones),
            aplicadas,
            identificadorFuerte);
        return new ResultadoPuntaje(texto, atributo, final, critico, reglas.Compatibility, sugerida, banda, identificadorFuerte, advertenciaIdentificador, explicacion);
    }

    public static string ExplicacionJson(ExplicacionPar explicacion)
    {
        var documento = new
        {
            textScore = explicacion.TextScore,
            attributeScore = explicacion.AttributeScore,
            criticalCompatibility = explicacion.CriticalCompatibility,
            presentationDiffs = explicacion.PresentationDiffs,
            matched = explicacion.Matched,
            missing = explicacion.Missing,
            conflicts = explicacion.Conflicts,
            suggestedRelation = explicacion.SuggestedRelation,
            reason = explicacion.Reason,
            rulesApplied = explicacion.RulesApplied,
            strongIdMatch = explicacion.StrongIdMatch
        };
        return JsonSerializer.Serialize(documento);
    }

    internal static int Ratio(string izquierda, string derecha)
    {
        if (izquierda.Length == 0 && derecha.Length == 0)
        {
            return 100;
        }

        var distancia = Levenshtein(izquierda, derecha);
        var suma = izquierda.Length + derecha.Length;
        return (int)Math.Round(100m * (suma - distancia) / suma, MidpointRounding.AwayFromZero);
    }

    private static SuggestedRelation Sugerir(CriticalCompatibility critico, PairCompatibility par) =>
        critico == CriticalCompatibility.Compatible && par == PairCompatibility.Compatible ? SuggestedRelation.Exact
        : critico == CriticalCompatibility.Compatible && par == PairCompatibility.Variant ? SuggestedRelation.Variant
        : SuggestedRelation.None;

    private static ConfidenceBand Banda(decimal final, ConfiguracionMatching configuracion, bool fuerte, PairCompatibility par)
    {
        if (fuerte && par is PairCompatibility.Compatible or PairCompatibility.Variant)
        {
            return ConfidenceBand.High;
        }

        if (final >= configuracion.UmbralAlto)
        {
            return ConfidenceBand.High;
        }

        return final >= configuracion.UmbralRevision ? ConfidenceBand.Review : ConfidenceBand.Low;
    }

    private static (decimal Numerador, decimal Denominador, CriticalCompatibility Critico, List<object> Matched, List<object> Missing, List<object> Conflicts, List<object> Presentacion, List<string> Reglas)
        Recorrer(LadoHomologacion izquierda, LadoHomologacion derecha)
    {
        var mapaA = izquierda.Attributes.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var mapaB = derecha.Attributes.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var definiciones = izquierda.DefinicionesCategoria.Count > 0 ? izquierda.DefinicionesCategoria : derecha.DefinicionesCategoria;
        decimal numerador = 0;
        decimal denominador = 0;
        var faltaCritico = false;
        var conflictoCritico = false;
        var matched = new List<object>();
        var missing = new List<object>();
        var conflicts = new List<object>();
        var presentacion = new List<object>();
        var reglas = new List<string>();
        foreach (var definicion in definiciones.OrderBy(item => item.Code, StringComparer.OrdinalIgnoreCase))
        {
            mapaA.TryGetValue(definicion.Code, out var a);
            mapaB.TryGetValue(definicion.Code, out var b);
            if (definicion.Role == AttributeRole.Presentation)
            {
                if (a is not null && b is not null && !Mismo(a, b))
                {
                    presentacion.Add(new { attr = definicion.Code, a = Valor(a), b = Valor(b) });
                }

                continue;
            }

            if (definicion.Role != AttributeRole.Identity)
            {
                continue;
            }

            var evaluableA = Evaluable(a);
            var evaluableB = Evaluable(b);
            if (evaluableA && evaluableB)
            {
                var peso = definicion.MatchingWeight <= 0 ? 1m : definicion.MatchingWeight;
                denominador += peso;
                if (Mismo(a!, b!))
                {
                    numerador += peso;
                    matched.Add(new { attr = definicion.Code, a = Valor(a!), b = Valor(b!) });
                }
                else
                {
                    conflicts.Add(new { attr = definicion.Code, a = Valor(a!), b = Valor(b!), critical = definicion.IsCritical });
                    if (definicion.IsCritical)
                    {
                        conflictoCritico = true;
                    }
                }

                if (definicion.IsCritical)
                {
                    reglas.Add(definicion.Code + ".CRITICAL");
                }
            }
            else if (definicion.IsCritical && (!evaluableA || !evaluableB))
            {
                faltaCritico = true;
                missing.Add(new { attr = definicion.Code, side = !evaluableA && !evaluableB ? "both" : !evaluableA ? "a" : "b" });
            }
            else if (evaluableA ^ evaluableB)
            {
                missing.Add(new { attr = definicion.Code, side = evaluableA ? "b" : "a" });
            }
        }

        var critico = conflictoCritico ? CriticalCompatibility.Conflict
            : faltaCritico ? CriticalCompatibility.Unknown
            : CriticalCompatibility.Compatible;
        return (numerador, denominador, critico, matched, missing, conflicts, presentacion, reglas);
    }

    private static bool Evaluable(ValorAtributoHomologacion? valor) =>
        valor is not null && !valor.IsUnknown && (valor.ValueText is not null || valor.ValueDecimal is not null || valor.ValueInteger is not null || valor.ValueBoolean is not null);

    private static bool Mismo(ValorAtributoHomologacion a, ValorAtributoHomologacion b)
    {
        if (a.ValueText is not null || b.ValueText is not null)
        {
            return string.Equals(a.ValueText?.Trim(), b.ValueText?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        return a.ValueDecimal == b.ValueDecimal && a.ValueInteger == b.ValueInteger && a.ValueBoolean == b.ValueBoolean;
    }

    private static object? Valor(ValorAtributoHomologacion valor) =>
        valor.ValueText is not null ? valor.ValueText : valor.ValueDecimal ?? (object?)valor.ValueInteger ?? valor.ValueBoolean;

    private static List<string> Tokens(string texto) =>
        texto.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.ToLower(CultureInfo.InvariantCulture))
            .ToList();

    private static decimal TokenSortRatio(IReadOnlyList<string> izquierda, IReadOnlyList<string> derecha)
    {
        var a = string.Join(' ', izquierda.OrderBy(item => item, StringComparer.Ordinal));
        var b = string.Join(' ', derecha.OrderBy(item => item, StringComparer.Ordinal));
        return Ratio(a, b);
    }

    private static decimal TokenSetRatio(IReadOnlyList<string> izquierda, IReadOnlyList<string> derecha)
    {
        var conjuntoA = izquierda.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var conjuntoB = derecha.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var interseccion = conjuntoA.Intersect(conjuntoB, StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal).ToList();
        var soloA = conjuntoA.Except(conjuntoB, StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal);
        var soloB = conjuntoB.Except(conjuntoA, StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal);
        var baseComun = string.Join(' ', interseccion);
        var ladoA = string.Join(' ', interseccion.Concat(soloA));
        var ladoB = string.Join(' ', interseccion.Concat(soloB));
        return Math.Max(Ratio(baseComun, ladoA), Math.Max(Ratio(baseComun, ladoB), Ratio(ladoA, ladoB)));
    }

    private static int Levenshtein(string izquierda, string derecha)
    {
        var anterior = new int[derecha.Length + 1];
        var actual = new int[derecha.Length + 1];
        for (var j = 0; j <= derecha.Length; j++)
        {
            anterior[j] = j;
        }

        for (var i = 1; i <= izquierda.Length; i++)
        {
            actual[0] = i;
            for (var j = 1; j <= derecha.Length; j++)
            {
                var costo = izquierda[i - 1] == derecha[j - 1] ? 0 : 1;
                actual[j] = Math.Min(Math.Min(actual[j - 1] + 1, anterior[j] + 1), anterior[j - 1] + costo);
            }

            (anterior, actual) = (actual, anterior);
        }

        return anterior[derecha.Length];
    }
}
