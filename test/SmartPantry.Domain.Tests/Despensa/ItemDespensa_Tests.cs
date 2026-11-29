using System;
using Shouldly;
using Xunit;

namespace SmartPantry.Despensa;

public class ItemDespensa_Tests
{
    [Fact]
    public void Should_Create_ItemDespensa_With_Correct_Initial_Values()
    {
        var id = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var productoId = Guid.NewGuid();
        var fechaVencimiento = DateTime.UtcNow.AddDays(10);

        var item = new ItemDespensa(id, usuarioId, productoId, fechaVencimiento);

        item.Id.ShouldBe(id);
        item.UsuarioId.ShouldBe(usuarioId);
        item.ProductoId.ShouldBe(productoId);
        item.FechaVencimiento.ShouldBe(fechaVencimiento);
        item.EsConsumido.ShouldBeFalse();
    }

    [Fact]
    public void Should_Allow_Creating_ItemDespensa_Without_Expiration_Date()
    {
        var id = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var productoId = Guid.NewGuid();

        var item = new ItemDespensa(id, usuarioId, productoId, null);

        item.FechaVencimiento.ShouldBeNull();
        item.EsConsumido.ShouldBeFalse();
    }

    [Fact]
    public void MarcarComoConsumido_Should_Set_EsConsumido_To_True()
    {
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
        item.EsConsumido.ShouldBeFalse();

        item.MarcarComoConsumido();

        item.EsConsumido.ShouldBeTrue();
    }

    [Fact]
    public void ActualizarFechaVencimiento_Should_Update_Date_Correctly()
    {
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow.AddDays(5));
        var nuevaFecha = DateTime.UtcNow.AddDays(20);

        item.ActualizarFechaVencimiento(nuevaFecha);
        item.FechaVencimiento.ShouldBe(nuevaFecha);

        item.ActualizarFechaVencimiento(null);
        item.FechaVencimiento.ShouldBeNull();
    }
}
