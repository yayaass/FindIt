using FindIt.Business.Notifications;
using FindIt.Persistence.Entities;
using FindIt.Persistence.Storage;
using Microsoft.AspNetCore.Http;

namespace FindIt.Tests.Support
{
    // A clock the tests can move forward (retry back-off, QAS5 delivery time).
    public sealed class ManualClock : TimeProvider
    {
        public ManualClock(DateTimeOffset start)
        {
            Now = start;
        }

        public DateTimeOffset Now { get; private set; }

        public override DateTimeOffset GetUtcNow() => Now;

        public void Advance(TimeSpan by) => Now = Now.Add(by);
    }

    // Photo storage that keeps files in memory.
    public sealed class FakePhotoStorage : IPhotoStorage
    {
        public Dictionary<string, byte[]> Files { get; } = new();

        public long MaxBytes { get; set; } = 5 * 1024 * 1024;

        public bool FailOnSave { get; set; }

        public PhotoCheck Check(IFormFile file)
        {
            if (file.Length > MaxBytes) return new PhotoCheck(PhotoCheckResult.TooLarge, "Too large.");
            if (file.ContentType.StartsWith("image/") == false) return new PhotoCheck(PhotoCheckResult.InvalidType, "Not an image.");
            return new PhotoCheck(PhotoCheckResult.Ok, null);
        }

        public async Task<string> SaveAsync(int itemId, IFormFile file)
        {
            if (FailOnSave) throw new IOException("Disk full (injected).");
            using MemoryStream ms = new MemoryStream();
            await file.CopyToAsync(ms);
            string name = $"{itemId}_{Guid.NewGuid():N}.png";
            Files[name] = ms.ToArray();
            return name;
        }

        public Task<string> ImportAsync(int itemId, string sourceFilePath) => Task.FromResult($"{itemId}.png");

        public Task<Stream?> OpenAsync(string fileName) =>
            Task.FromResult<Stream?>(Files.TryGetValue(fileName, out byte[]? b) ? new MemoryStream(b) : null);

        public void Delete(string fileName) => Files.Remove(fileName);

        public static IFormFile Image(int sizeBytes, string contentType = "image/png")
        {
            MemoryStream stream = new MemoryStream(new byte[sizeBytes]);
            return new FormFile(stream, 0, sizeBytes, "photo", "photo.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }
    }

    // Fault injection at "before step 12": the outbox write fails, so SaveChanges is never reached.
    public sealed class ThrowingNotificationService : INotificationService
    {
        public void Queue(int claimId, ClaimStatus decision, string recipient)
        {
            throw new InjectedFaultException("Server failure injected before SaveChanges (QAS4 point A).");
        }
    }

    public sealed class InjectedFaultException : Exception
    {
        public InjectedFaultException(string message) : base(message)
        {
        }
    }
}
