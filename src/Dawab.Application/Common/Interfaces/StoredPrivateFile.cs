namespace Dawab.Application.Common.Interfaces;

public sealed record StoredPrivateFile(Stream Content, string ContentType, string FileName);
