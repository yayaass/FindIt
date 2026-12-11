using Microsoft.AspNetCore.Http;

namespace FindIt.Persistence.Storage
{
    // IPhotoStorage (M2 Section 4). Only PhotoStorage touches the photo folder.
    public interface IPhotoStorage
    {
        long MaxBytes { get; }

        // Returns an error message, or null when the file is acceptable (IF1: 400 and 413).
        PhotoCheck Check(IFormFile file);

        Task<string> SaveAsync(int itemId, IFormFile file);

        // Copies an existing image file (used by the demo seed data).
        Task<string> ImportAsync(int itemId, string sourceFilePath);

        Task<Stream?> OpenAsync(string fileName);

        void Delete(string fileName);
    }

    public enum PhotoCheckResult
    {
        Ok,
        TooLarge,
        InvalidType
    }

    public record PhotoCheck(PhotoCheckResult Result, string? Message)
    {
        public bool IsOk => Result == PhotoCheckResult.Ok;
    }
}
