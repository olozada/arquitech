namespace Arquitectos.Tests;

public sealed class PublicacionApiNoIncluyeDatosTests
{
    [Fact]
    public void El_publish_de_la_api_no_incluye_la_carpeta_datos()
    {
        var raiz = DirectorioRaiz();
        var salida = Path.Combine(Path.GetTempPath(), "arq-publish-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(salida);
        try
        {
            var codigo = Ejecutar(
                $"dotnet publish \"{Path.Combine(raiz, "backend", "src", "Arquitectos.Api", "Arquitectos.Api.csproj")}\" -c Release -o \"{salida}\" --nologo -v q");
            Assert.Equal(0, codigo);
            Assert.False(Directory.Exists(Path.Combine(salida, "datos")));
        }
        finally
        {
            if (Directory.Exists(salida))
            {
                Directory.Delete(salida, recursive: true);
            }
        }
    }

    private static int Ejecutar(string comando)
    {
        using var proceso = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c " + comando,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        });
        Assert.NotNull(proceso);
        proceso.WaitForExit();
        return proceso.ExitCode;
    }

    private static string DirectorioRaiz()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "backend", "Arquitectos.sln")))
        {
            directorio = directorio.Parent;
        }

        Assert.NotNull(directorio);
        return directorio!.FullName;
    }
}