using System.Text.Json;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public static class ConsensoAtributosMpsi
{
    public const string Violacion = "CLUSTER_INVARIANT_VIOLATION";

    public static string Proponer(IReadOnlyList<int> miembros, IReadOnlyDictionary<int, LadoHomologacion> lados)
    {
        var definiciones = lados[miembros[0]].DefinicionesCategoria
            .Where(item => item.Role == AttributeRole.Identity)
            .OrderBy(item => item.Id)
            .ToList();
        var filas = new List<object>();
        foreach (var definicion in definiciones)
        {
            var conocidos = new List<(int Id, string Valor)>();
            var desconocidos = new List<int>();
            foreach (var miembro in miembros)
            {
                var atributo = lados[miembro].Attributes.FirstOrDefault(item => item.Code.Equals(definicion.Code, StringComparison.OrdinalIgnoreCase));
                if (atributo is null || atributo.IsUnknown || atributo.ValueText is null && atributo.ValueDecimal is null)
                {
                    desconocidos.Add(miembro);
                    continue;
                }

                conocidos.Add((miembro, atributo.ValueText ?? atributo.ValueDecimal?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? ""));
            }

            string estado;
            string? valor;
            if (conocidos.Count == 0)
            {
                estado = "Unknown";
                valor = null;
            }
            else if (conocidos.Select(item => item.Valor).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
            {
                estado = desconocidos.Count == 0 ? "Agreed" : "PartiallyUnknown";
                valor = conocidos[0].Valor;
            }
            else if (!definicion.IsCritical && definicion.AllowsVariant)
            {
                estado = "Varies";
                valor = null;
            }
            else
            {
                estado = "Conflict";
                valor = null;
            }

            filas.Add(new
            {
                attributeId = definicion.Id,
                status = estado,
                value = valor,
                knownIn = conocidos.Select(item => item.Id).ToArray(),
                unknownIn = desconocidos.ToArray()
            });
        }

        return JsonSerializer.Serialize(filas);
    }
}
