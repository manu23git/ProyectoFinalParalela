using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal static class Program
{
    private const int SegundosPorMinuto = 60;
    private const int PrimerTramo = 8 * SegundosPorMinuto;
    private const int SegundoTramo = 12 * SegundosPorMinuto;
    private const int TercerTramo = 5 * SegundosPorMinuto;
    private const int Semilla = 12345;
    private const int Repeticiones = 7;

    private readonly record struct Escenario(byte Trafico1, byte Trafico2, byte Trafico3);

    private static void Main()
    {
        ProbarModelo();
        ProbarAcumulador();
        ProbarParalelo();

        Console.WriteLine($"{RuntimeInformation.FrameworkDescription} | {RuntimeInformation.OSDescription} | " +
            $"{Environment.ProcessorCount} procesadores lógicos disponibles");
        Console.WriteLine($"Medianas de {Repeticiones} mediciones por versión. Semilla {Semilla}.");
        Console.WriteLine();
        Console.WriteLine(
            $"{"Entregas",11} {"Sec. (ms)",11} {"Par. (ms)",11} {"Speedup",9} " +
            $"{"Prom. (min)",12} {"Mín. (min)",10} {"Máx. (min)",10} {"<= 30 min",10} {"> 45 min",10}");

        foreach (int cantidad in new[] { 10_000, 100_000, 1_000_000 })
        {
            var escenarios = GenerarEscenarios(cantidad, Semilla);
            var (resultado, secuencialMs, paraleloMs) = Medir(escenarios);

            Console.WriteLine(
                $"{cantidad,11:N0} {secuencialMs,11:F3} {paraleloMs,11:F3} {secuencialMs / paraleloMs,8:F2}x " +
                $"{resultado.PromedioMinutos,12:F2} {resultado.Minimo / 60.0,10:F2} " +
                $"{resultado.Maximo / 60.0,10:F2} {resultado.PorcentajeHasta30,9:F2}% {resultado.PorcentajeMasDe45,9:F2}%");
        }

        Console.WriteLine("Los resultados secuenciales y paralelos coinciden en las pruebas.");
    }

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

    // Cada grupo de iteraciones usa su propio acumulador local, así no hay condiciones de carrera.
    private static Acumulador EjecutarParalelo(Escenario[] escenarios)
    {
        var total = new Acumulador();
        var candado = new object();

        Parallel.For(
            0, escenarios.Length,
            () => new Acumulador(),                                  
            (i, estado, local) =>
            {
                local.Agregar(CalcularTiempoEntrega(escenarios[i])); 
                return local;
            },
            local =>                                                 
            {
                lock (candado)
                {
                    total.Combinar(local);                           
                }
            });

        return total;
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

    private static void ProbarParalelo()
    {
        foreach (int cantidad in new[] { 0, 1, 7 })
        {
            var escenarios = GenerarEscenarios(cantidad, Semilla);
            ValidarResultados(cantidad, EjecutarSecuencial(escenarios), EjecutarParalelo(escenarios));
        }
    }

    private static void ValidarResultados(int cantidad, Acumulador referencia, Acumulador resultado)
    {
        if (referencia.Cantidad != cantidad || resultado.Cantidad != cantidad)
            throw new InvalidOperationException(
                $"Se esperaban {cantidad:N0} entregas. Se procesaron {referencia.Cantidad:N0} y {resultado.Cantidad:N0}.");

        if (referencia.SumaSegundos != resultado.SumaSegundos ||
            referencia.Minimo != resultado.Minimo ||
            referencia.Maximo != resultado.Maximo ||
            referencia.HastaTreintaMin != resultado.HastaTreintaMin ||
            referencia.MasDeCuarentaYCinco != resultado.MasDeCuarentaYCinco)
        {
            throw new InvalidOperationException($"Los acumuladores difieren con {cantidad:N0} entregas.");
        }
    }

    private static (Acumulador Resultado, double SecuencialMs, double ParaleloMs) Medir(Escenario[] escenarios)
    {
        // Una ejecución de cada versión para calentar y obtener la referencia.
        var referencia = EjecutarSecuencial(escenarios);
        ValidarResultados(escenarios.Length, referencia, EjecutarParalelo(escenarios));

        var secuencial = new double[Repeticiones];
        var paralelo = new double[Repeticiones];

        // Alterna el orden para que ambas versiones ejecuten primero en algunas rondas.
        for (int i = 0; i < Repeticiones; i++)
        {
            if (i % 2 == 0)
            {
                secuencial[i] = Cronometrar(EjecutarSecuencial);
                paralelo[i] = Cronometrar(EjecutarParalelo);
            }
            else
            {
                paralelo[i] = Cronometrar(EjecutarParalelo);
                secuencial[i] = Cronometrar(EjecutarSecuencial);
            }
        }

        Array.Sort(secuencial);
        Array.Sort(paralelo);
        return (referencia, secuencial[Repeticiones / 2], paralelo[Repeticiones / 2]);

        double Cronometrar(Func<Escenario[], Acumulador> ejecutar)
        {
            long inicio = Stopwatch.GetTimestamp();
            var resultado = ejecutar(escenarios);
            double milisegundos = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
            ValidarResultados(escenarios.Length, referencia, resultado);
            return milisegundos;
        }
    }
}
