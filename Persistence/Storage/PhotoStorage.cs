using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace FindIt.Persistence.Storage
{
    // PhotoStorage (M2 component catalog, Persistence layer). Saves optional item photos in the
    // Photo Folder on disk. The database stores only the file name (change C2 of M2, T5).
    public class PhotoStorage : IPhotoStorage
    {
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

        private readonly string _root;

        public PhotoStorage(IConfiguration configuration, IWebHostEnvironment environment)
        {
            string folder = configuration["Storage:PhotoFolder"] ?? Path.Combine("App_Data", "photos");

            _root = Path.IsPathRooted(folder)
                ? folder
                : Path.Combine(environment.ContentRootPath, folder);

            long maxMb = configuration.GetValue<long?>("Storage:MaxPhotoMegabytes") ?? 5;
            MaxBytes = maxMb * 1024 * 1024;

            Directory.CreateDirectory(_root);
        }

        public long MaxBytes { get; }

        public PhotoCheck Check(IFormFile file)
        {
            if (file.Length > MaxBytes)
            {
                return new PhotoCheck(PhotoCheckResult.TooLarge,
                    $"The photo is too large. The limit is {MaxBytes / (1024 * 1024)} MB.");
            }

            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            bool typeOk = AllowedExtensions.Contains(extension)
                          && (file.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false);

            if (typeOk == false || file.Length == 0)
            {
                return new PhotoCheck(PhotoCheckResult.InvalidType,
                    "Please upload a JPG, PNG, WEBP or GIF image.");
            }

            return new PhotoCheck(PhotoCheckResult.Ok, null);
        }

        public async Task<string> SaveAsync(int itemId, IFormFile file)
        {
            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            string fileName = $"{itemId}_{Guid.NewGuid():N}{extension}";
            string path = Path.Combine(_root, fileName);

            await using FileStream stream = new FileStream(path, FileMode.CreateNew);
            await file.CopyToAsync(stream);

            return fileName;
        }

        public async Task<string> ImportAsync(int itemId, string sourceFilePath)
        {
            string extension = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            string fileName = $"{itemId}_{Guid.NewGuid():N}{extension}";

            await using FileStream source = File.OpenRead(sourceFilePath);
            await using FileStream target = new FileStream(Path.Combine(_root, fileName), FileMode.CreateNew);
            await source.CopyToAsync(target);

            return fileName;
        }

        public Task<Stream?> OpenAsync(string fileName)
        {
            // Refuse anything that is not a plain file name (no folders, no "..").
            if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
            {
                return Task.FromResult<Stream?>(null);
            }

            string path = Path.Combine(_root, fileName);

            if (File.Exists(path) == false)
            {
                return Task.FromResult<Stream?>(null);
            }

            Stream stream = File.OpenRead(path);
            return Task.FromResult<Stream?>(stream);
        }

        public void Delete(string fileName)
        {
            if (Path.GetFileName(fileName) != fileName)
            {
                return;
            }

            string path = Path.Combine(_root, fileName);

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
