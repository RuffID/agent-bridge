namespace AgentBridge.Files;

/// <summary>Текст одной части документа или доступной записи архива.</summary>
public record FilePart(string Name, string Format, string Text, bool Truncated = false);
