using System.Runtime.CompilerServices;

namespace Arquitectos.Tests;

internal static class EntornoPruebas
{
    [ModuleInitializer]
    internal static void Configurar()
    {
        Environment.SetEnvironmentVariable("Mpsi__Trabajador", "false");
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Default", "Warning");
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Override__Microsoft", "Warning");
        Environment.SetEnvironmentVariable("Serilog__MinimumLevel__Override__Microsoft.AspNetCore", "Warning");
        Environment.SetEnvironmentVariable("Observabilidad__EscribirLogArchivo", "false");
    }
}
