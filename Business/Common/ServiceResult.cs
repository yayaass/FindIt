namespace FindIt.Business.Common
{
    // The outcome of a business operation. Controllers translate it to HTTP status codes
    // (Section 4 of M2: 400, 403, 404, 409).
    public enum ResultStatus
    {
        Ok,
        Invalid,
        NotFound,
        Forbidden,
        Conflict,
        PayloadTooLarge
    }

    public class ServiceResult
    {
        protected ServiceResult(ResultStatus status, string? message)
        {
            Status = status;
            Message = message;
        }

        public ResultStatus Status { get; }

        public string? Message { get; }

        public bool Succeeded => Status == ResultStatus.Ok;

        public static ServiceResult Ok(string? message = null) => new ServiceResult(ResultStatus.Ok, message);

        public static ServiceResult Invalid(string message) => new ServiceResult(ResultStatus.Invalid, message);

        public static ServiceResult NotFound(string message) => new ServiceResult(ResultStatus.NotFound, message);

        public static ServiceResult Forbidden(string message) => new ServiceResult(ResultStatus.Forbidden, message);

        public static ServiceResult Conflict(string message) => new ServiceResult(ResultStatus.Conflict, message);
    }

    public class ServiceResult<T> : ServiceResult
    {
        private ServiceResult(ResultStatus status, string? message, T? value)
            : base(status, message)
        {
            Value = value;
        }

        public T? Value { get; }

        public static ServiceResult<T> Success(T value) => new ServiceResult<T>(ResultStatus.Ok, null, value);

        public static ServiceResult<T> Fail(ResultStatus status, string message) => new ServiceResult<T>(status, message, default);
    }
}
