namespace AgentBridge.Files;

/// <summary>Точная замена текста или присваивание значения ячейке указанного листа.</summary>
public sealed record FileChange(string Target, string Value);
