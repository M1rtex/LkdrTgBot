namespace Application.Models;

public sealed class LkdrAuthRequiredException() : Exception("An LKDR session must exist.");

public class LkdrAuthRejectedException(int statusCode)
    : Exception($"LKDR token exchange rejected (HTTP {statusCode}).");