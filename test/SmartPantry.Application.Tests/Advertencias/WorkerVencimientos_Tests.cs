using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using SmartPantry.Despensa;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Xunit;

namespace SmartPantry.Advertencias;

public class WorkerVencimientos_Tests
{
    [Fact]
    public async Task WorkerVencimientos_DobleEjecucion_No_Deberia_Generar_Advertencias_Duplicadas()
    {
        // Arrange
        var fechaReferencia = new DateTime(2026, 11, 26, 14, 0, 0, DateTimeKind.Utc);
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), fechaReferencia.AddDays(1));
        var items = new List<ItemDespensa> { item };
        var advertencias = new List<AdvertenciaVencimiento>();

        var itemRepo = Substitute.For<IRepository<ItemDespensa, Guid>>();
        itemRepo.GetListAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(items));
        itemRepo.GetListAsync(Arg.Any<Expression<Func<ItemDespensa, bool>>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(items));

        var advRepo = Substitute.For<IRepository<AdvertenciaVencimiento, Guid>>();
        advRepo.GetQueryableAsync().Returns(_ => Task.FromResult(advertencias.AsQueryable()));
        advRepo.InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var nueva = call.Arg<AdvertenciaVencimiento>();
                if (!advertencias.Any(x => x.ItemDespensaId == nueva.ItemDespensaId && x.TipoAdvertencia == nueva.TipoAdvertencia))
                {
                    advertencias.Add(nueva);
                }
                return Task.FromResult(nueva);
            });

        var clock = Substitute.For<IClock>();
        clock.Now.Returns(fechaReferencia);

        var guidGen = Substitute.For<IGuidGenerator>();
        guidGen.Create().Returns(_ => Guid.NewGuid());

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IGuidGenerator)).Returns(guidGen);

        var gestor = new GestorAdvertenciasVencimiento(itemRepo, advRepo, clock)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };

        // Act: ejecutar dos ciclos consecutivos sobre los mismos datos
        await gestor.ProcessExpirationsAsync(fechaReferencia);
        await gestor.ProcessExpirationsAsync(fechaReferencia);

        // Assert: solo debe existir una advertencia activa para el ítem
        advertencias.Count.ShouldBe(1);
        advertencias.Single().ItemDespensaId.ShouldBe(item.Id);
        advertencias.Single().EsActiva.ShouldBeTrue();
    }
}