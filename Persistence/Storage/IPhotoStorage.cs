using Microsoft.AspNetCore.Http;

namespace FindIt.Persistence.Storage
{
    public interface IPhotoStorage
    {
        Task<string> SaveAsync(int itemId, IFormFile file);

        Task<Stream?> OpenAsync(string fileName);
    }
}