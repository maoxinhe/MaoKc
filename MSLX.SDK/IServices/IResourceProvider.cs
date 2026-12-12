using System.Collections.Generic;
using System.Threading.Tasks;
using MKC.SDK.Models.Resources;

namespace MKC.SDK.IServices
{
    public interface IResourceProvider
    {
        ResourceProviderType ProviderType { get; }
        
        Task<ResourceSearchResult> SearchAsync(ResourceSearchFilter filter);
        
        Task<Resource> GetResourceAsync(string id, bool useMirror = true);
        
        Task<IEnumerable<ResourceVersion>> GetVersionsAsync(string id, string gameVersion = null, string loader = null, bool useMirror = true);
    }
}
