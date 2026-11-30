using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Xunit;

namespace SmartPantry.EntityFrameworkCore.Applications;

[Collection(SmartPantryTestConsts.CollectionDefinitionName)]
public class DespensaAppServiceSecurityTests : SmartPantryEntityFrameworkCoreTestBase
{
    private readonly IDespensaAppService _despensaAppService;
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IRepository<ItemDespensa, Guid> _pantryItemRepository;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;

    public DespensaAppServiceSecurityTests()
    {
        _despensaAppService = GetRequiredService<IDespensaAppService>();
        _productoRepository = GetRequiredService<IRepository<Producto, Guid>>();
        _pantryItemRepository = GetRequiredService<IRepository<ItemDespensa, Guid>>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    private IDisposable ChangeUser(Guid userId)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, "test-" + userId),
            new Claim(AbpClaimTypes.Email, $"test-{userId}@test.com")
        }, "FakeAuth"));

        return _currentPrincipalAccessor.Change(principal);
    }

    private IDisposable ChangeToAnonymousUser()
    {
        return _currentPrincipalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity()));
    }

    [Fact]
    public async Task No_Deberia_Permitir_Consultar_Items_De_Otro_Usuario()
    {
        // Arrange
        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();

        var producto = await _productoRepository.InsertAsync(
            new Producto(Guid.NewGuid(), "Arroz", "Rice", "7790000000001", "1 kg")
        );

        // Usuario 1 agrega un ítem a su despensa
        Guid itemUser1Id;
        using (ChangeUser(user1Id))
        {
            var creado = await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = producto.Id,
                FechaVencimiento = DateTime.Today.AddDays(30)
            });
            itemUser1Id = creado.Id;

            // Usuario 1 sí puede ver su propio ítem
            var listaUser1 = await _despensaAppService.GetListAsync(new GetDespensaListInput());
            listaUser1.Items.ShouldContain(x => x.Id == itemUser1Id);
        }

        // Act & Assert: Usuario 2 consulta su despensa
        using (ChangeUser(user2Id))
        {
            var listaUser2 = await _despensaAppService.GetListAsync(new GetDespensaListInput());

            // La consulta de Usuario 2 NO debe incluir el ítem del Usuario 1
            listaUser2.Items.ShouldNotContain(x => x.Id == itemUser1Id);
            listaUser2.TotalCount.ShouldBe(0);
        }
    }

    [Fact]
    public async Task No_Deberia_Permitir_Modificar_Item_De_Otro_Usuario()
    {
        // Arrange
        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();
        var fechaOriginal = DateTime.Today.AddDays(10);
        var fechaModificada = DateTime.Today.AddDays(20);

        var producto = await _productoRepository.InsertAsync(
            new Producto(Guid.NewGuid(), "Leche", "Milk", "7790000000002", "1 L")
        );

        Guid itemUser1Id;
        using (ChangeUser(user1Id))
        {
            var creado = await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = producto.Id,
                FechaVencimiento = fechaOriginal
            });
            itemUser1Id = creado.Id;
        }

        // Act & Assert: Usuario 2 intenta modificar el ítem de Usuario 1
        using (ChangeUser(user2Id))
        {
            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.UpdateAsync(itemUser1Id, new UpdateDespensaDto
                {
                    FechaVencimiento = fechaModificada
                });
            });
        }

        // Verificar que el ítem de Usuario 1 no fue alterado
        var itemEnDb = await _pantryItemRepository.GetAsync(itemUser1Id);
        itemEnDb.FechaVencimiento.ShouldBe(fechaOriginal);
    }

    [Fact]
    public async Task No_Deberia_Permitir_Marcar_Consumido_Ni_Eliminar_Item_De_Otro_Usuario()
    {
        // Arrange
        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();

        var producto = await _productoRepository.InsertAsync(
            new Producto(Guid.NewGuid(), "Fideos", "Pasta", "7790000000003", "500 g")
        );

        Guid itemUser1Id;
        using (ChangeUser(user1Id))
        {
            var creado = await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = producto.Id,
                FechaVencimiento = DateTime.Today.AddDays(15)
            });
            itemUser1Id = creado.Id;
        }

        // Act & Assert: Usuario 2 intenta consumirlo y eliminarlo
        using (ChangeUser(user2Id))
        {
            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.MarcarConsumidoAsync(itemUser1Id);
            });

            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.DeleteAsync(itemUser1Id);
            });
        }

        // Verificar que el ítem sigue existiendo y no está consumido
        var itemEnDb = await _pantryItemRepository.GetAsync(itemUser1Id);
        itemEnDb.EsConsumido.ShouldBeFalse();
    }

    [Fact]
    public async Task No_Deberia_Permitir_Consultar_Guardar_Ni_Eliminar_Nota_Privada_De_Otro_Usuario()
    {
        // Arrange
        var user1Id = Guid.NewGuid();
        var user2Id = Guid.NewGuid();
        const string notaOriginal = "Nota privada del usuario 1";

        var producto = await _productoRepository.InsertAsync(
            new Producto(Guid.NewGuid(), "Café", "Coffee", "7790000000004", "250 g")
        );

        Guid itemUser1Id;
        using (ChangeUser(user1Id))
        {
            var creado = await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = producto.Id,
                FechaVencimiento = DateTime.Today.AddDays(25)
            });
            itemUser1Id = creado.Id;

            await _despensaAppService.GuardarNotaPrivadaAsync(
                itemUser1Id,
                new GuardarNotaPrivadaDto { Contenido = notaOriginal });
        }

        // Act & Assert: Usuario 2 intenta consultar, editar y borrar la nota del ítem de Usuario 1
        using (ChangeUser(user2Id))
        {
            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.GetNotaPrivadaAsync(itemUser1Id);
            });

            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.GuardarNotaPrivadaAsync(
                    itemUser1Id,
                    new GuardarNotaPrivadaDto { Contenido = "Intento de sobrescribir" });
            });

            await Should.ThrowAsync<EntityNotFoundException>(async () =>
            {
                await _despensaAppService.EliminarNotaPrivadaAsync(itemUser1Id);
            });
        }

        // Verificar que la nota de Usuario 1 sigue intacta
        using (ChangeUser(user1Id))
        {
            var notaEnDb = await _despensaAppService.GetNotaPrivadaAsync(itemUser1Id);
            notaEnDb.ShouldNotBeNull();
            notaEnDb.Contenido.ShouldBe(notaOriginal);
        }
    }

    [Fact]
    public async Task No_Deberia_Permitir_Acceso_Anonimo_A_Notas_Privadas_Ni_Despensa()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var producto = await _productoRepository.InsertAsync(
            new Producto(Guid.NewGuid(), "Azúcar", "Sugar", "7790000000005", "1 kg")
        );

        Guid itemId;
        using (ChangeUser(ownerId))
        {
            var creado = await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = producto.Id,
                FechaVencimiento = DateTime.Today.AddDays(20)
            });
            itemId = creado.Id;
        }

        // Act & Assert: sin usuario autenticado debe ser rechazado
        using (ChangeToAnonymousUser())
        {
            await Should.ThrowAsync<InvalidOperationException>(async () =>
            {
                await _despensaAppService.GetListAsync(new GetDespensaListInput());
            });

            await Should.ThrowAsync<InvalidOperationException>(async () =>
            {
                await _despensaAppService.GetNotaPrivadaAsync(itemId);
            });

            await Should.ThrowAsync<InvalidOperationException>(async () =>
            {
                await _despensaAppService.GuardarNotaPrivadaAsync(
                    itemId,
                    new GuardarNotaPrivadaDto { Contenido = "Anónimo" });
            });
        }
    }
}