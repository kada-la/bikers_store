using System;
using System.Diagnostics;

namespace InventoryManagementSystem.Domain.Common;

public class Result
{
    public bool IsSuccess { get; }

    public string? ErrorMessage { get; }

    public string? ErrorCode { get; }

    public bool IsFailure => !IsSuccess;

    protected Result(bool isSuccess, string? errorMessage, string? errorCode)
    {
        if (isSuccess && !string.IsNullOrWhiteSpace(errorMessage))
            throw new InvalidOperationException("A successful result cannot have an error message.");
        if (!isSuccess && string.IsNullOrWhiteSpace(errorMessage))
            throw new InvalidOperationException("A failed result must have an error message.");

        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        ErrorCode = errorCode;
    }

    public static Result Success() => new(true, null, null);

    public static Result Failure(string errorMessage, string? errorCode = null) => new(false, errorMessage, errorCode);

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(string errorMessage) => Result<T>.Failure(errorMessage);
}

public class Result<T> : Result
{
    private readonly T? _value;

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access the value of a failed result.");

    protected Result(bool isSuccess, T? value, string? errorMessage, string? errorCode)
        : base(isSuccess, errorMessage, errorCode)
    {
        _value = value;
    }

    public static Result<T> Success(T value) => new(true, value, null, null);

    public new static Result<T> Failure(string errorMessage, string? errorCode = null) => new(false, default, errorMessage, errorCode);
}
