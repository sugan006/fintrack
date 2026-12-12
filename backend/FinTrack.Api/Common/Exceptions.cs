namespace FinTrack.Api.Common;

public class NotFoundException(string message) : Exception(message);
public class BadRequestException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);
public class ForbiddenException(string message) : Exception(message);
public class TooManyRequestsException(string message) : Exception(message);