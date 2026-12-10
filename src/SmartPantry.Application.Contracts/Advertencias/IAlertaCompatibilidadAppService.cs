using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace SmartPantry.Advertencias;

public interface IAlertaCompatibilidadAppService : IApplicationService
{
    Task<ListResultDto<string>> GetClavesDescartadasAsync();
    Task DescartarAsync(DescartarAlertaCompatibilidadInput input);
}
