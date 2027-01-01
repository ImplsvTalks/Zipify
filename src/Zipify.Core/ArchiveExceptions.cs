using Zipify.Core.Models;

namespace Zipify.Core;

/// <summary>Base type for all archive-operation failures Zipify raises deliberately.</summary>
public class ArchiveException : Exception
{
    public ArchiveException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Thrown when a format is asked to do something it cannot (e.g. create a RAR archive).</summary>
public sealed class NotSupportedByFormatException : ArchiveException
{
    public ArchiveFormat Format { get; }
    public string Operation { get; }

    public NotSupportedByFormatException(ArchiveFormat format, string operation)
        : base($"The {format} format does not support: {operation}.")
    {
        Format = format;
        Operation = operation;
    }
}

/// <summary>Thrown when a password is required but missing, or is incorrect.</summary>
public sealed class InvalidPasswordException : ArchiveException
{
    public bool PasswordWasProvided { get; }

    public InvalidPasswordException(bool passwordWasProvided)
        : base(passwordWasProvided
            ? "The supplied password is incorrect."
            : "This archive is encrypted and requires a password.")
    {
        PasswordWasProvided = passwordWasProvided;
    }
}

/// <summary>Thrown when a file is not a recognized/supported archive.</summary>
public sealed class UnsupportedArchiveException : ArchiveException
{
    public UnsupportedArchiveException(string path)
        : base($"The file is not a recognized or supported archive: {path}") { }
}
