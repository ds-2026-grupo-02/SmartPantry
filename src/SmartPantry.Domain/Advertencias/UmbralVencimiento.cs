using System;

namespace SmartPantry.Advertencias;

public class UmbralVencimiento
{
    public const int DiasPorDefecto = 3;

    public int Dias { get; }

    public UmbralVencimiento(int dias = DiasPorDefecto)
    {
        if (dias < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dias), "El umbral de días no puede ser negativo.");
        }

        Dias = dias;
    }

    public static UmbralVencimiento PorDefecto() => new(DiasPorDefecto);
}