using System;

namespace Communication.Core.Utils
{
    public class OperationResult
    {
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }
        public Exception? Exception { get; set; }

        public static OperationResult Success() => new OperationResult { IsSuccess = true };
        public static OperationResult Failure(string message, Exception? ex = null) => new OperationResult { IsSuccess = false, ErrorMessage = message, Exception = ex };
    }

    public class OperationResult<T> : OperationResult
    {
        public T? Data { get; set; }

        public static OperationResult<T> Success(T data) => new OperationResult<T> { IsSuccess = true, Data = data };
        public new static OperationResult<T> Failure(string message, Exception? ex = null) => new OperationResult<T> { IsSuccess = false, ErrorMessage = message, Exception = ex };
    }
}
