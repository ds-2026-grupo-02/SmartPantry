using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.Users;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace SmartPantry.Perfil;

public class PerfilAppService_Tests
{
    private const string FotoPerfilKey = "FotoPerfil";
    private const string EmailOriginal = "juan@smartpantry.test";

    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0];

    private readonly Guid _usuarioId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IdentityUserManager _userManager;
    private readonly IdentityUser _usuario;

    public PerfilAppService_Tests()
    {
        _userManager = CrearUserManagerSustituto();
        _usuario = new IdentityUser(_usuarioId, "juan", EmailOriginal)
        {
            Name = "Juan",
            Surname = "Pérez"
        };

        _currentUser.Id.Returns(_usuarioId);
        _currentUser.IsAuthenticated.Returns(true);

        _userManager.GetByIdAsync(_usuarioId).Returns(_usuario);
        _userManager.UpdateAsync(Arg.Any<IdentityUser>()).Returns(IdentityResult.Success);
        _userManager.SetEmailAsync(Arg.Any<IdentityUser>(), Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetPhoneNumberAsync(Arg.Any<IdentityUser>(), Arg.Any<string>()).Returns(IdentityResult.Success);
    }

    /// <summary>
    /// IdentityUserManager es una clase concreta: se sustituye con NSubstitute (sus métodos son virtuales)
    /// pasando un IdentityUserStore real con dependencias falsas. El resto de dependencias del constructor
    /// no se usan porque todos los métodos invocados por el servicio quedan sustituidos.
    /// </summary>
    private static IdentityUserManager CrearUserManagerSustituto()
    {
        var store = new IdentityUserStore(
            Substitute.For<IIdentityUserRepository>(),
            Substitute.For<IIdentityRoleRepository>(),
            Substitute.For<IGuidGenerator>(),
            Substitute.For<ILogger<IdentityRoleStore>>(),
            Substitute.For<ILookupNormalizer>());

        return Substitute.For<IdentityUserManager>(
            store,
            null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null, null, null);
    }

    private PerfilAppService CrearServicio()
    {
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ICurrentUser)).Returns(_currentUser);

        return new PerfilAppService(_userManager)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };
    }

    private ActualizarPerfilDto InputSinCambiosDeContacto() => new()
    {
        Name = "Juan Carlos",
        Surname = "Gómez",
        Email = EmailOriginal,
        PhoneNumber = null
    };

    private static byte[] CrearBytesPng(int tamanoTotalMinimo = 16)
    {
        var tamano = Math.Max(tamanoTotalMinimo, PngHeader.Length);
        var bytes = new byte[tamano];
        Buffer.BlockCopy(PngHeader, 0, bytes, 0, PngHeader.Length);
        for (var i = PngHeader.Length; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(i % 251);
        }

        return bytes;
    }

    private static byte[] CrearBytesJpeg(int tamanoTotalMinimo = 16)
    {
        var tamano = Math.Max(tamanoTotalMinimo, JpegHeader.Length);
        var bytes = new byte[tamano];
        Buffer.BlockCopy(JpegHeader, 0, bytes, 0, JpegHeader.Length);
        for (var i = JpegHeader.Length; i < bytes.Length; i++)
        {
            bytes[i] = (byte)((i * 3) % 251);
        }

        return bytes;
    }

    private static byte[] CrearBytesWebp(int tamanoTotalMinimo = 16)
    {
        var tamano = Math.Max(tamanoTotalMinimo, 16);
        var bytes = new byte[tamano];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
        var chunkSize = tamano - 8;
        BitConverter.GetBytes(chunkSize).CopyTo(bytes, 4);
        Encoding.ASCII.GetBytes("WEBP").CopyTo(bytes, 8);
        for (var i = 12; i < bytes.Length; i++)
        {
            bytes[i] = (byte)((i * 5) % 251);
        }

        return bytes;
    }

    [Fact]
    public async Task ActualizarFotoAsync_Con_MagicBytes_Distintos_Al_Prefijo_Mime_Deberia_Lanzar_Excepcion()
    {
        var bytesJpeg = CrearBytesJpeg();
        var fotoDisfrazadaComoPng = $"data:image/png;base64,{Convert.ToBase64String(bytesJpeg)}";
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = fotoDisfrazadaComoPng }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarFotoAsync_Con_Svg_Disfrazado_De_Png_Deberia_Lanzar_Excepcion()
    {
        var svgBytes = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"10\" height=\"10\"/></svg>");
        var svgDisfrazadoComoPng = $"data:image/png;base64,{Convert.ToBase64String(svgBytes)}";
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = svgDisfrazadoComoPng }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\t")]
    public async Task ActualizarFotoAsync_Con_Whitespace_Interno_En_Base64_Deberia_Lanzar_Excepcion(string separador)
    {
        var base64Png = Convert.ToBase64String(CrearBytesPng());
        var puntoMedio = base64Png.Length / 2;
        var base64ConEspacioInterno = $"{base64Png[..puntoMedio]}{separador}{base64Png[puntoMedio..]}";
        var fotoConWhitespace = $"data:image/png;base64,{base64ConEspacioInterno}";
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = fotoConWhitespace }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Theory]
    [InlineData("data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=")]
    [InlineData("data:image/gif;base64,R0lGODlhAQAB")]
    [InlineData("image/png;base64,AAAA")]
    [InlineData("texto-sin-prefijo")]
    public async Task ActualizarFotoAsync_Con_Formato_O_Mime_No_Permitido_Deberia_Lanzar_Excepcion(string fotoInvalida)
    {
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = fotoInvalida }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarFotoAsync_Con_Base64_Corrupto_Deberia_Lanzar_Excepcion()
    {
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = "data:image/png;base64,@@@no-base64@@@" }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarFotoAsync_Mayor_A_2MB_Deberia_Lanzar_Excepcion()
    {
        const int dosMbEnBytes = 2 * 1024 * 1024;
        var bytesExcedidos = CrearBytesPng(dosMbEnBytes + 1);
        var base64Excedido = $"data:image/png;base64,{Convert.ToBase64String(bytesExcedidos)}";

        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = base64Excedido }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    

    [Fact]
    public async Task ActualizarFotoAsync_Exactamente_En_2MB_Con_Webp_Deberia_Guardar()
    {
        const int dosMbEnBytes = 2 * 1024 * 1024;
        var bytesExactos = CrearBytesWebp(dosMbEnBytes);
        var fotoValida = $"data:image/webp;base64,{Convert.ToBase64String(bytesExactos)}";

        var servicio = CrearServicio();

        var resultado = await servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = fotoValida });

        resultado.ShouldBe(fotoValida);
        _usuario.GetProperty<string>(FotoPerfilKey).ShouldBe(fotoValida);
        await _userManager.Received(1).UpdateAsync(_usuario);
    }

    [Fact]
    public async Task GetAsync_Deberia_Mapear_Datos_Del_Usuario_Actual_Incluida_La_Foto()
    {
        _usuario.SetProperty(FotoPerfilKey, "data:image/png;base64,AAAA");
        var servicio = CrearServicio();

        var resultado = await servicio.GetAsync();

        resultado.Id.ShouldBe(_usuarioId);
        resultado.UserName.ShouldBe("juan");
        resultado.Name.ShouldBe("Juan");
        resultado.Surname.ShouldBe("Pérez");
        resultado.Email.ShouldBe(EmailOriginal);
        resultado.PhoneNumber.ShouldBeNull();
        resultado.FotoPerfil.ShouldBe("data:image/png;base64,AAAA");
        await _userManager.Received(1).GetByIdAsync(_usuarioId);
    }

    [Fact]
    public async Task GetAsync_Con_Nombre_Y_Apellido_Nulos_Deberia_Devolver_Cadenas_Vacias_Y_Sin_Foto()
    {
        _usuario.Name = null!;
        _usuario.Surname = null!;
        var servicio = CrearServicio();

        var resultado = await servicio.GetAsync();

        resultado.Name.ShouldBe(string.Empty);
        resultado.Surname.ShouldBe(string.Empty);
        resultado.FotoPerfil.ShouldBeNull();
    }

    [Fact]
    public async Task ActualizarPerfilAsync_Sin_Cambios_De_Email_Ni_Telefono_Deberia_Actualizar_Solo_Nombre()
    {
        var servicio = CrearServicio();

        var resultado = await servicio.ActualizarPerfilAsync(InputSinCambiosDeContacto());

        resultado.Name.ShouldBe("Juan Carlos");
        resultado.Surname.ShouldBe("Gómez");
        resultado.Email.ShouldBe(EmailOriginal);
        await _userManager.DidNotReceive().SetEmailAsync(Arg.Any<IdentityUser>(), Arg.Any<string>());
        await _userManager.DidNotReceive().SetPhoneNumberAsync(Arg.Any<IdentityUser>(), Arg.Any<string>());
        await _userManager.Received(1).UpdateAsync(_usuario);
    }

    [Fact]
    public async Task ActualizarPerfilAsync_Con_Email_Y_Telefono_Nuevos_Deberia_Actualizarlos()
    {
        var servicio = CrearServicio();
        var input = InputSinCambiosDeContacto();
        input.Email = "nuevo@smartpantry.test";
        input.PhoneNumber = "3434123456";

        await servicio.ActualizarPerfilAsync(input);

        await _userManager.Received(1).SetEmailAsync(_usuario, "nuevo@smartpantry.test");
        await _userManager.Received(1).SetPhoneNumberAsync(_usuario, "3434123456");
        await _userManager.Received(1).UpdateAsync(_usuario);
    }

    [Fact]
    public async Task ActualizarPerfilAsync_Si_Falla_El_Email_Deberia_Lanzar_Excepcion_Sin_Guardar()
    {
        _userManager.SetEmailAsync(Arg.Any<IdentityUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Failed(new IdentityError { Code = "DuplicateEmail" }));
        var servicio = CrearServicio();
        var input = InputSinCambiosDeContacto();
        input.Email = "duplicado@smartpantry.test";

        var ex = await Should.ThrowAsync<BusinessException>(() => servicio.ActualizarPerfilAsync(input));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilActualizarEmailError);
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarPerfilAsync_Si_Falla_El_Telefono_Deberia_Lanzar_Excepcion_Sin_Guardar()
    {
        _userManager.SetPhoneNumberAsync(Arg.Any<IdentityUser>(), Arg.Any<string>())
            .Returns(IdentityResult.Failed(new IdentityError { Code = "InvalidPhoneNumber" }));
        var servicio = CrearServicio();
        var input = InputSinCambiosDeContacto();
        input.PhoneNumber = "invalido";

        var ex = await Should.ThrowAsync<BusinessException>(() => servicio.ActualizarPerfilAsync(input));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilActualizarTelefonoError);
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarPerfilAsync_Si_Falla_El_Guardado_Deberia_Lanzar_Excepcion()
    {
        _userManager.UpdateAsync(Arg.Any<IdentityUser>())
            .Returns(IdentityResult.Failed(new IdentityError { Code = "ConcurrencyFailure" }));
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() => servicio.ActualizarPerfilAsync(InputSinCambiosDeContacto()));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilActualizarError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task ActualizarFotoAsync_Con_Foto_Vacia_Deberia_Lanzar_Excepcion_Sin_Consultar_Usuario(string? foto)
    {
        var servicio = CrearServicio();

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = foto! }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
        await _userManager.DidNotReceive().GetByIdAsync(Arg.Any<Guid>());
        await _userManager.DidNotReceive().UpdateAsync(Arg.Any<IdentityUser>());
    }

    [Fact]
    public async Task ActualizarFotoAsync_Valida_Deberia_Guardar_La_Foto_En_Las_Propiedades_Extra()
    {
        var foto = $"data:image/jpeg;base64,{Convert.ToBase64String(CrearBytesJpeg())}";
        var servicio = CrearServicio();

        var resultado = await servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = foto });

        resultado.ShouldBe(foto);
        _usuario.GetProperty<string>(FotoPerfilKey).ShouldBe(foto);
        await _userManager.Received(1).UpdateAsync(_usuario);
    }

    [Fact]
    public async Task ActualizarFotoAsync_Si_Falla_El_Guardado_Deberia_Lanzar_Excepcion()
    {
        _userManager.UpdateAsync(Arg.Any<IdentityUser>())
            .Returns(IdentityResult.Failed(new IdentityError { Code = "Error" }));
        var servicio = CrearServicio();
        var fotoPng = $"data:image/png;base64,{Convert.ToBase64String(CrearBytesPng())}";

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = fotoPng }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilActualizarFotoError);
    }

    [Fact]
    public async Task EliminarFotoAsync_Deberia_Quitar_La_Foto_Y_Guardar()
    {
        _usuario.SetProperty(FotoPerfilKey, "data:image/png;base64,AAAA");
        var servicio = CrearServicio();

        await servicio.EliminarFotoAsync();

        _usuario.HasProperty(FotoPerfilKey).ShouldBeFalse();
        await _userManager.Received(1).UpdateAsync(_usuario);
    }

    [Fact]
    public async Task ActualizarFotoAsync_Deberia_Fallar_Cuando_Tiene_Prefijo_Valido_Sin_Payload()
    {
        var servicio = CrearServicio();
        var input = new ActualizarFotoDto
        {
            FotoBase64 = "data:image/png;base64,"
        };

        var ex = await Should.ThrowAsync<BusinessException>(() =>
            servicio.ActualizarFotoAsync(input));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.PerfilFotoInvalida);
    }
}