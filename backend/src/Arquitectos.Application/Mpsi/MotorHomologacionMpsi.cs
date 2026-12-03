using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public sealed record ReferenciaMatching(
    int Id,
    int SupplierId,
    int? CategoryId,
    string FormaBusqueda,
    string ApprovalFingerprint,
    LadoHomologacion Lado,
    IReadOnlyList<SupplierProductIdentifier> Identificadores);

public sealed record ProductoMatching(
    int Id,
    int CategoryId,
    string FormaBusqueda,
    string ApprovalFingerprint,
    LadoHomologacion Lado);

public sealed record RechazoMatching(
    int OrigenId,
    int? DestinoReferenciaId,
    int? DestinoProductoId,
    string FingerprintOrigen,
    string FingerprintDestino);

public sealed record CandidatoGenerado(
    int OrigenId,
    int? DestinoReferenciaId,
    int? DestinoProductoId,
    int RangoOrigen,
    int? RangoDestino,
    ResultadoPuntaje Puntaje,
    EvaluationReason Motivo,
    bool VisibleOrigen,
    bool VisibleDestino,
    CandidateStatus Estado);

public sealed record ClusterGenerado(
    int Orden,
    int CategoryId,
    ClusterKind Tipo,
    decimal? MinPairScore,
    string AtributosJson,
    string MatrizJson,
    IReadOnlyList<int> Miembros,
    IReadOnlyDictionary<int, int?> Alternativa);

public sealed record ResultadoCorrida(
    IReadOnlyList<CandidatoGenerado> Candidatos,
    IReadOnlyList<ClusterGenerado> Clusteres);

public static class MotorHomologacionMpsi
{
    public static ResultadoCorrida Ejecutar(
        IReadOnlyList<ReferenciaMatching> referencias,
        IReadOnlyList<ProductoMatching> productos,
        IReadOnlyList<RechazoMatching> rechazos,
        ConfiguracionMatching? configuracion = null)
    {
        configuracion ??= new ConfiguracionMatching();
        var activas = referencias.Where(item => item.CategoryId is not null).OrderBy(item => item.Id).ToList();
        var pares = new Dictionary<(int, int), ParEvaluado>();
        for (var i = 0; i < activas.Count; i++)
        {
            for (var j = i + 1; j < activas.Count; j++)
            {
                var a = activas[i];
                var b = activas[j];
                if (a.SupplierId == b.SupplierId || a.CategoryId != b.CategoryId)
                {
                    continue;
                }

                pares[(a.Id, b.Id)] = Evaluar(a, b, configuracion);
            }
        }

        var modoB = new List<ParProducto>();
        foreach (var referencia in activas)
        {
            foreach (var producto in productos.Where(item => item.CategoryId == referencia.CategoryId).OrderBy(item => item.Id))
            {
                modoB.Add(EvaluarProducto(referencia, producto, configuracion));
            }
        }

        var rangos = Rangos(activas, pares, modoB);
        var guardados = new Dictionary<(int, int), CandidatoGenerado>();
        foreach (var par in pares.Values)
        {
            var rangoA = rangos.Referencia[(par.Menor, par.Mayor)];
            var rangoB = rangos.Referencia[(par.Mayor, par.Menor)];
            if (rangoA > configuracion.MaxAlmacenados && rangoB > configuracion.MaxAlmacenados && !par.Puntaje.IdentificadorFuerte)
            {
                continue;
            }

            guardados[(par.Menor, par.Mayor)] = Fila(par, rangoA, rangoB, EvaluationReason.TopN, configuracion, rechazos);
        }

        foreach (var par in modoB)
        {
            var rango = rangos.Producto[(par.ReferenciaId, par.ProductoId)];
            if (rango > configuracion.MaxAlmacenados && !par.Puntaje.IdentificadorFuerte)
            {
                continue;
            }

            guardados[(-par.ReferenciaId, par.ProductoId)] = FilaProducto(par, rango, configuracion, rechazos);
        }

        var clusters = FormarClusters(activas, pares, guardados, configuracion, rechazos, rangos);
        return new ResultadoCorrida(guardados.Values.OrderBy(item => item.OrigenId).ThenBy(item => item.DestinoReferenciaId).ThenBy(item => item.DestinoProductoId).ToList(), clusters);
    }

    private static List<ClusterGenerado> FormarClusters(
        IReadOnlyList<ReferenciaMatching> activas,
        Dictionary<(int, int), ParEvaluado> pares,
        Dictionary<(int, int), CandidatoGenerado> guardados,
        ConfiguracionMatching configuracion,
        IReadOnlyList<RechazoMatching> rechazos,
        RangosCalculados rangos)
    {
        var proveedores = activas.ToDictionary(item => item.Id, item => item.SupplierId);
        var elegibles = pares.Values
            .Where(item => item.Puntaje.Par is PairCompatibility.Compatible or PairCompatibility.Variant or PairCompatibility.Unknown
                && item.Puntaje.FinalScore >= configuracion.UmbralRevision)
            .OrderByDescending(item => item.Puntaje.FinalScore)
            .ThenByDescending(item => item.Puntaje.AttributeScore ?? decimal.MinValue)
            .ThenByDescending(item => item.Puntaje.TextScore)
            .ThenBy(item => item.Menor)
            .ThenBy(item => item.Mayor)
            .ToList();
        var grupos = new List<List<int>>();
        foreach (var par in elegibles)
        {
            var indiceA = grupos.FindIndex(grupo => grupo.Contains(par.Menor));
            var indiceB = grupos.FindIndex(grupo => grupo.Contains(par.Mayor));
            if (indiceA < 0 && indiceB < 0)
            {
                grupos.Add([par.Menor, par.Mayor]);
            }
            else if (indiceA >= 0 && indiceB < 0 && Cabe(grupos[indiceA], par.Mayor, pares, configuracion, proveedores))
            {
                grupos[indiceA].Add(par.Mayor);
            }
            else if (indiceB >= 0 && indiceA < 0 && Cabe(grupos[indiceB], par.Menor, pares, configuracion, proveedores))
            {
                grupos[indiceB].Add(par.Menor);
            }
        }

        foreach (var grupo in grupos)
        {
            foreach (var miembro in grupo.ToList())
            {
                foreach (var otro in grupo)
                {
                    if (otro == miembro)
                    {
                        continue;
                    }

                    var clave = Clave(miembro, otro);
                    if (guardados.ContainsKey(clave))
                    {
                        continue;
                    }

                    var par = pares[clave];
                    var rangoA = rangos.Referencia[(par.Menor, par.Mayor)];
                    var rangoB = rangos.Referencia[(par.Mayor, par.Menor)];
                    guardados[clave] = Fila(par, rangoA, rangoB, EvaluationReason.ClusterCheck, configuracion, rechazos) with
                    {
                        VisibleOrigen = false,
                        VisibleDestino = false
                    };
                }
            }
        }

        var porId = activas.ToDictionary(item => item.Id);
        var lados = activas.ToDictionary(item => item.Id, item => item.Lado);
        var resultado = new List<ClusterGenerado>();
        var orden = 1;
        var asignados = new HashSet<int>();
        foreach (var grupo in grupos)
        {
            var miembros = grupo.OrderBy(item => item).ToList();
            foreach (var miembro in miembros)
            {
                asignados.Add(miembro);
            }

            var puntajes = new List<decimal>();
            var matriz = new List<object>();
            for (var i = 0; i < miembros.Count; i++)
            {
                for (var j = i + 1; j < miembros.Count; j++)
                {
                    var par = pares[Clave(miembros[i], miembros[j])];
                    puntajes.Add(par.Puntaje.FinalScore);
                    matriz.Add(new { a = par.Menor, b = par.Mayor, score = par.Puntaje.FinalScore, critical = par.Puntaje.Critico.ToString() });
                }
            }

            resultado.Add(new ClusterGenerado(
                orden++,
                porId[miembros[0]].CategoryId!.Value,
                ClusterKind.Multi,
                puntajes.Min(),
                ConsensoAtributosMpsi.Proponer(miembros, lados),
                System.Text.Json.JsonSerializer.Serialize(matriz),
                miembros,
                Alternativas(miembros, grupos)));
        }

        foreach (var referencia in activas.Where(item => !asignados.Contains(item.Id)))
        {
            resultado.Add(new ClusterGenerado(
                orden++,
                referencia.CategoryId!.Value,
                ClusterKind.Single,
                null,
                ConsensoAtributosMpsi.Proponer([referencia.Id], lados),
                "[]",
                [referencia.Id],
                new Dictionary<int, int?>()));
        }

        return resultado;
    }

    private static bool Cabe(List<int> grupo, int candidato, Dictionary<(int, int), ParEvaluado> pares, ConfiguracionMatching configuracion, Dictionary<int, int> proveedores)
    {
        if (grupo.Any(miembro => proveedores[miembro] == proveedores[candidato]))
        {
            return false;
        }

        foreach (var miembro in grupo)
        {
            var par = pares[Clave(miembro, candidato)];
            if (par.Puntaje.Par == PairCompatibility.Conflict || par.Puntaje.FinalScore < configuracion.UmbralRevision)
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<int, int?> Alternativas(IReadOnlyList<int> miembros, List<List<int>> grupos)
    {
        var mapa = new Dictionary<int, int?>();
        foreach (var miembro in miembros)
        {
            var otro = grupos.FindIndex(grupo => grupo.Contains(miembro) && !grupo.OrderBy(item => item).SequenceEqual(miembros));
            mapa[miembro] = otro < 0 ? null : otro + 1;
        }

        return mapa;
    }

    private static (int, int) Clave(int a, int b) => a < b ? (a, b) : (b, a);

    private static RangosCalculados Rangos(
        IReadOnlyList<ReferenciaMatching> activas,
        Dictionary<(int, int), ParEvaluado> pares,
        List<ParProducto> productos)
    {
        var referencia = new Dictionary<(int, int), int>();
        var producto = new Dictionary<(int, int), int>();
        foreach (var origen in activas)
        {
            var lista = new List<(int Destino, bool EsProducto, ResultadoPuntaje Puntaje, int CanonicoA, int CanonicoB)>();
            foreach (var par in pares.Values.Where(item => item.Menor == origen.Id || item.Mayor == origen.Id))
            {
                var destino = par.Menor == origen.Id ? par.Mayor : par.Menor;
                lista.Add((destino, false, par.Puntaje, par.Menor, par.Mayor));
            }

            var ordenados = lista
                .OrderByDescending(item => item.Puntaje.FinalScore)
                .ThenByDescending(item => item.Puntaje.AttributeScore ?? decimal.MinValue)
                .ThenByDescending(item => item.Puntaje.TextScore)
                .ThenBy(item => item.CanonicoA)
                .ThenBy(item => item.CanonicoB)
                .ToList();
            for (var i = 0; i < ordenados.Count; i++)
            {
                var item = ordenados[i];
                referencia[(origen.Id, item.Destino)] = i + 1;
            }

            var contraProductos = productos.Where(item => item.ReferenciaId == origen.Id)
                .OrderByDescending(item => item.Puntaje.FinalScore)
                .ThenByDescending(item => item.Puntaje.AttributeScore ?? decimal.MinValue)
                .ThenByDescending(item => item.Puntaje.TextScore)
                .ThenBy(item => item.ProductoId)
                .ToList();
            for (var i = 0; i < contraProductos.Count; i++)
            {
                producto[(origen.Id, contraProductos[i].ProductoId)] = i + 1;
            }
        }

        return new RangosCalculados(referencia, producto);
    }

    private static CandidatoGenerado Fila(
        ParEvaluado par,
        int rangoMenor,
        int rangoMayor,
        EvaluationReason motivo,
        ConfiguracionMatching configuracion,
        IReadOnlyList<RechazoMatching> rechazos)
    {
        var suprimido = Suprimido(par.Menor, par.Mayor, null, par.FingerprintMenor, par.FingerprintMayor, rechazos);
        return new CandidatoGenerado(
            par.Menor,
            par.Mayor,
            null,
            rangoMenor,
            rangoMayor,
            par.Puntaje,
            motivo,
            !suprimido && rangoMenor <= configuracion.MaxCandidatos,
            !suprimido && rangoMayor <= configuracion.MaxCandidatos,
            suprimido ? CandidateStatus.Suppressed : CandidateStatus.Pending);
    }

    private static CandidatoGenerado FilaProducto(ParProducto par, int rango, ConfiguracionMatching configuracion, IReadOnlyList<RechazoMatching> rechazos)
    {
        var suprimido = Suprimido(par.ReferenciaId, null, par.ProductoId, par.FingerprintReferencia, par.FingerprintProducto, rechazos);
        return new CandidatoGenerado(
            par.ReferenciaId,
            null,
            par.ProductoId,
            rango,
            null,
            par.Puntaje,
            EvaluationReason.TopN,
            !suprimido && rango <= configuracion.MaxCandidatos,
            false,
            suprimido ? CandidateStatus.Suppressed : CandidateStatus.Pending);
    }

    private static bool Suprimido(int origen, int? referencia, int? producto, string fingerprintOrigen, string fingerprintDestino, IReadOnlyList<RechazoMatching> rechazos) =>
        rechazos.Any(item =>
            MismosLados(item, origen, referencia, producto)
            && item.FingerprintOrigen == fingerprintOrigen
            && item.FingerprintDestino == fingerprintDestino);

    private static bool MismosLados(RechazoMatching rechazo, int origen, int? referencia, int? producto)
    {
        if (producto is not null)
        {
            return rechazo.DestinoProductoId == producto && rechazo.OrigenId == origen;
        }

        return rechazo.DestinoProductoId is null
            && ((rechazo.OrigenId == origen && rechazo.DestinoReferenciaId == referencia)
                || (rechazo.OrigenId == referencia && rechazo.DestinoReferenciaId == origen));
    }

    private static ParEvaluado Evaluar(ReferenciaMatching a, ReferenciaMatching b, ConfiguracionMatching configuracion)
    {
        var menor = a.Id < b.Id ? a : b;
        var mayor = a.Id < b.Id ? b : a;
        var fuerte = IdentificadoresFuertesMpsi.CoincidenIdentificadoresFuertes(menor.Identificadores, mayor.Identificadores, out _);
        var puntaje = PuntajeHomologacionMpsi.Calcular(menor.Lado, mayor.Lado, menor.FormaBusqueda, mayor.FormaBusqueda, configuracion, fuerte, null);
        if (fuerte && puntaje.Par == PairCompatibility.Conflict)
        {
            puntaje = puntaje with { AdvertenciaIdentificador = IdentificadoresFuertesMpsi.ContradiccionIdentificador };
        }

        return new ParEvaluado(menor.Id, mayor.Id, menor.ApprovalFingerprint, mayor.ApprovalFingerprint, puntaje);
    }

    private static ParProducto EvaluarProducto(ReferenciaMatching referencia, ProductoMatching producto, ConfiguracionMatching configuracion)
    {
        var puntaje = PuntajeHomologacionMpsi.Calcular(referencia.Lado, producto.Lado, referencia.FormaBusqueda, producto.FormaBusqueda, configuracion, false, null);
        return new ParProducto(referencia.Id, producto.Id, referencia.ApprovalFingerprint, producto.ApprovalFingerprint, puntaje);
    }

    private sealed record ParEvaluado(int Menor, int Mayor, string FingerprintMenor, string FingerprintMayor, ResultadoPuntaje Puntaje);

    private sealed record ParProducto(int ReferenciaId, int ProductoId, string FingerprintReferencia, string FingerprintProducto, ResultadoPuntaje Puntaje);

    private sealed record RangosCalculados(Dictionary<(int, int), int> Referencia, Dictionary<(int, int), int> Producto);
}
