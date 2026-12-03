using System;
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
	}

	[Fact]
	public async Task ActualizarFotoAsync_Valida_Deberia_Guardar_La_Foto_En_Las_Propiedades_Extra()
	{
		const string foto = "data:image/jpeg;base64,BBBB";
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

		var ex = await Should.ThrowAsync<BusinessException>(() =>
			servicio.ActualizarFotoAsync(new ActualizarFotoDto { FotoBase64 = "data:image/png;base64,CCCC" }));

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
}
