using System.Collections.Generic;
using System.Threading.Tasks;
using MKC.SDK.Models.Resources;

namespace MKC.SDK.IServices
{
    public interface IUnifiedResourceService
    {
        Task<ResourceSearchResult> SearchAsync(ResourceSearchFilter filter);
        
        Task<Resource> GetResourceAsync(string id, ResourceProviderType providerType, bool useMirror = true);
        
        Task<IEnumerable<ResourceVersion>> GetVersionsAsync(string id, ResourceProviderType providerType, string gameVersion = null, string loader = null, bool useMirror = true);
    }
}
