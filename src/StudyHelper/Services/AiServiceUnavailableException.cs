namespace StudyHelper.Services;

public sealed class AiServiceUnavailableException(string message, Exception innerException)
    : Exception(message, innerException);
