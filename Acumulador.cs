internal sealed class Acumulador
{
    // Límites en segundos (el trabajo interno es siempre en segundos enteros).
    public const int LimiteHasta30 = 30 * 60;   // 1800: entra con <= 1800
    public const int LimiteMasDe45 = 45 * 60;   // 2700: cuenta solo con > 2700

    public long Cantidad { get; private set; }
    public long SumaSegundos { get; private set; }
    public int Minimo { get; private set; } = int.MaxValue;
    public int Maximo { get; private set; } = int.MinValue;
    public long HastaTreintaMin { get; private set; }
    public long MasDeCuarentaYCinco { get; private set; }

    public void Agregar(int segundos)
    {
        Cantidad++;
        SumaSegundos += segundos;
        if (segundos < Minimo) Minimo = segundos;
        if (segundos > Maximo) Maximo = segundos;
        if (segundos <= LimiteHasta30) HastaTreintaMin++;
        if (segundos > LimiteMasDe45) MasDeCuarentaYCinco++;
    }

    // Une un acumulador local con este.
    public void Combinar(Acumulador otro)
    {
        if (otro.Cantidad == 0) return;
        Cantidad += otro.Cantidad;
        SumaSegundos += otro.SumaSegundos;
        if (otro.Minimo < Minimo) Minimo = otro.Minimo;
        if (otro.Maximo > Maximo) Maximo = otro.Maximo;
        HastaTreintaMin += otro.HastaTreintaMin;
        MasDeCuarentaYCinco += otro.MasDeCuarentaYCinco;
    }

    // Se calculan a partir de los totales.
    public double PromedioMinutos =>
        Cantidad == 0 ? 0 : (double)SumaSegundos / Cantidad / 60.0;
    public double PorcentajeHasta30 =>
        Cantidad == 0 ? 0 : 100.0 * HastaTreintaMin / Cantidad;
    public double PorcentajeMasDe45 =>
        Cantidad == 0 ? 0 : 100.0 * MasDeCuarentaYCinco / Cantidad;
}
