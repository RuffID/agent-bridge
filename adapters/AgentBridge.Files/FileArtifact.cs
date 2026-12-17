namespace AgentBridge.Files;

/// <summary>Готовая копия файла в памяти. Байты принадлежат вызывающему коду.</summary>
public sealed record FileArtifact(string Name, byte[] Bytes);
