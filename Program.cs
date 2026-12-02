using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

internal static class Program
{
    private const int SegundosPorMinuto = 60;
    private const int PrimerTramo = 8 * SegundosPorMinuto;
    private const int SegundoTramo = 12 * SegundosPorMinuto;
    private const int TercerTramo = 5 * SegundosPorMinuto;

    private readonly record struct Escenario(byte Trafico1, byte Trafico2, byte Trafico3);

    private static Escenario[] GenerarEscenarios(int cantidad, int semilla)
    {
        var aleatorio = new Random(semilla);
        var escenarios = new Escenario[cantidad];

        for (int i = 0; i < escenarios.Length; i++)
        {
            // El límite superior de Next es exclusivo: genera de 0 a 99.
            escenarios[i] = new Escenario((byte)aleatorio.Next(100), (byte)aleatorio.Next(100), (byte)aleatorio.Next(100));
        }

        return escenarios;
    }

    private static int CalcularTiempoEntrega(Escenario escenario) =>
        AjustarTramo(PrimerTramo, escenario.Trafico1) +
        AjustarTramo(SegundoTramo, escenario.Trafico2) +
        AjustarTramo(TercerTramo, escenario.Trafico3);

    private static int AjustarTramo(int segundosBase, byte trafico) =>
        trafico switch
        {
            < 60 => segundosBase,
            < 90 => segundosBase * 3 / 2,
            _ => segundosBase * 2
        };

    private static void ProbarModelo()
    {
        var casos = new (Escenario Escenario, int SegundosEsperados)[]
        {
            (new(59, 0, 0), 1500),
            (new(60, 0, 0), 1740),
            (new(89, 0, 0), 1740),
            (new(90, 0, 0), 1980),
            (new(0, 60, 90), 2160) // 8 + 18 + 10 minutos.
        };

        foreach (var caso in casos)
        {
            int obtenido = CalcularTiempoEntrega(caso.Escenario);
            if (obtenido != caso.SegundosEsperados)
                throw new InvalidOperationException(
                    $"Modelo: {caso.Escenario}. Esperado {caso.SegundosEsperados} s, obtenido {obtenido} s.");
        }
    }

    private static Acumulador EjecutarSecuencial(Escenario[] escenarios)
    {
        var acumulador = new Acumulador();
        for (int i = 0; i < escenarios.Length; i++)
            acumulador.Agregar(CalcularTiempoEntrega(escenarios[i]));
        return acumulador;
    }

    private static void ProbarAcumulador()
    {
        static void Verificar(bool condicion, string mensaje)
        {
            if (!condicion) throw new InvalidOperationException("Acumulador: " + mensaje);
        }

        // Límite de "hasta 30 minutos" (inclusive).
        var a = new Acumulador();
        a.Agregar(1800); a.Agregar(1801);
        Verificar(a.HastaTreintaMin == 1, "1800 s debe entrar en 'hasta 30' y 1801 s no.");

        // Límite de "más de 45 minutos" (estricto).
        var b = new Acumulador();
        b.Agregar(2700); b.Agregar(2701);
        Verificar(b.MasDeCuarentaYCinco == 1, "2700 s no es 'más de 45' y 2701 s sí.");

        // Mínimo, máximo, suma y combinación.
        var c = new Acumulador(); c.Agregar(1500); c.Agregar(2160);
        var d = new Acumulador(); d.Agregar(1980);
        c.Combinar(d);
        Verificar(c.Cantidad == 3 && c.SumaSegundos == 5640, "cantidad/suma tras combinar.");
        Verificar(c.Minimo == 1500 && c.Maximo == 2160, "mínimo/máximo tras combinar.");

        // Combinar un acumulador vacío no debe alterar nada.
        c.Combinar(new Acumulador());
        Verificar(c.Cantidad == 3 && c.Minimo == 1500, "combinar vacío.");
    }
}
