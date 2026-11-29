using System;
using Shouldly;
using Xunit;

namespace SmartPantry.Despensa;

public class NotaPrivadaDespensa_Tests
{
    [Fact]
    public void Should_Create_Valid_NotaPrivadaDespensa_And_Trim_Content()
    {
        var id = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var contenido = "   Comprar 2 unidades más la próxima vez   ";

        var nota = new NotaPrivadaDespensa(id, itemId, usuarioId, contenido);

        nota.Id.ShouldBe(id);
        nota.ItemDespensaId.ShouldBe(itemId);
        nota.UsuarioId.ShouldBe(usuarioId);
        nota.Contenido.ShouldBe("Comprar 2 unidades más la próxima vez");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_Throw_ArgumentException_When_Contenido_Is_Null_Or_Whitespace(string? contenidoInvalido)
    {
        var ex = Should.Throw<ArgumentException>(() =>
        {
            new NotaPrivadaDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), contenidoInvalido!);
        });

        ex.ParamName.ShouldBe("contenido");
        ex.Message.ShouldContain("no puede estar vacía");
    }

    [Fact]
    public void Should_Throw_ArgumentException_When_Contenido_Exceeds_MaxLength()
    {
        var contenidoLargo = new string('x', NotaPrivadaDespensa.MaxContenidoLength + 1);

        var ex = Should.Throw<ArgumentException>(() =>
        {
            new NotaPrivadaDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), contenidoLargo);
        });

        ex.ParamName.ShouldBe("contenido");
        ex.Message.ShouldContain($"no puede superar los {NotaPrivadaDespensa.MaxContenidoLength} caracteres");
    }

    [Fact]
    public void ActualizarContenido_Should_Update_And_Trim_When_Valid()
    {
        var nota = new NotaPrivadaDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Texto inicial");

        nota.ActualizarContenido("  Nuevo contenido actualizado  ");

        nota.Contenido.ShouldBe("Nuevo contenido actualizado");
    }

    [Fact]
    public void ActualizarContenido_Should_Throw_When_Invalid()
    {
        var nota = new NotaPrivadaDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Texto inicial");

        Should.Throw<ArgumentException>(() => nota.ActualizarContenido("   "));
        Should.Throw<ArgumentException>(() => nota.ActualizarContenido(new string('a', 501)));
    }
}
