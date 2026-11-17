using System.Text.Json;
using AgentBridge.Application;
using AgentBridge.Application.Models;
using AgentBridge.Application.Ports;
using AgentBridge.Application.Results;
using AgentBridge.Tokenization;
using Xunit;

namespace AgentBridge.Tests.Images;

/// <summary>Фотографии пользователя не являются connector-issued состоянием, но не получают вымышленный token budget.</summary>
public class InlineUserImageTests
{
    /// <summary>Разрешены только известные inline форматы с допустимой детализацией.</summary>
    [Theory]
    [InlineData("jpeg", "auto")]
    [InlineData("png", "low")]
    [InlineData("gif", "high")]
    [InlineData("webp", null)]
    public async Task InlineImageHasUnknownBudgetWithoutConnectorBinding(string mime, string? detail)
    {
        // Arrange
        Dictionary<string, object> part = new()
        {
            ["type"] = "input_image",
            ["image_url"] = $"data:image/{mime};base64,AQID"
        };
        if (detail is not null)
        {
            part.Add("detail", detail);
        }

        CanonicalModelItem image = new(JsonSerializer.SerializeToElement(new
        {
            type = "message", role = "user",
            content = new object[] { new { type = "input_text", text = "describe cat eyes" }, part }
        }));
        ContextTokenCounter inspector = new();
        ModelRequest request = new("gpt-5", "medium", "instructions", [image], []);

        // Act
        bool bound = inspector.HasConnectorBoundContent([image], TestContext.Current.CancellationToken);
        ContextTokenCount count = (await inspector.CountAsync(request, TestContext.Current.CancellationToken)).Data!;

        // Assert
        Assert.False(bound);
        Assert.True(inspector.HasOpaqueContent([image], TestContext.Current.CancellationToken));
        Assert.True(count.HasOpaqueContent);
        Assert.Null(count.EstimatedInputTokens);
        Assert.True(count.KnownTokens > 0);
        Assert.True(new ContextModelGuard(inspector, []).CheckUnboundInput([image], TestContext.Current.CancellationToken).Success);
    }

    /// <summary>Повреждённые/remote/unknown inputs не получают доверия от соседней корректной фотографии.</summary>
    [Theory]
    [InlineData("""{"type":"input_image","image_url":"https://example.invalid/cat.png"}""")]
    [InlineData("""{"type":"input_image","image_url":"data:image/png;base64,"}""")]
    [InlineData("""{"type":"input_image","image_url":"data:image/png;base64,%%%%"}""")]
    [InlineData("""{"type":"input_image","image_url":"data:image/svg+xml;base64,AQID"}""")]
    [InlineData("""{"type":"input_image","image_url":"data:image/png;base64,AQID","detail":"future"}""")]
    [InlineData("""{"type":"input_image","image_url":"data:image/png;base64,AQID","encrypted_content":"foreign"}""")]
    [InlineData("""{"type":"input_image","type":"input_image","image_url":"data:image/png;base64,AQID"}""")]
    [InlineData("""{"type":"input_image","image_url":"foreign","image_url":"data:image/png;base64,AQID"}""")]
    [InlineData("""{"type":"input_image","image_url":null}""")]
    [InlineData("""{"type":"input_file","file_id":"foreign"}""")]
    [InlineData("""{"type":"future","data":"foreign"}""")]
    public void UnknownPartsRemainBound(string part)
    {
        // Arrange
        CanonicalModelItem item = Item("""{"type":"message","role":"user","content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"},""" + part + "]}");
        ContextTokenCounter inspector = new();

        // Act
        ServiceResult result = new ContextModelGuard(inspector, []).CheckUnboundInput([item], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(inspector.HasConnectorBoundContent([item], TestContext.Current.CancellationToken));
        Assert.False(result.Success);
        Assert.Equal(ServiceErrorType.Unsupported, result.Error!.Type);
    }

    /// <summary>Другие роли и metadata сообщения не маскируются разрешённым image part.</summary>
    [Theory]
    [InlineData("""{"role":"assistant","content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""")]
    [InlineData("""{"role":"system","content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""")]
    [InlineData("""{"role":"user","role":"user","content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""")]
    [InlineData("""{"role":"user","future":true,"content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""")]
    [InlineData("""{"type":"reasoning","encrypted_content":"foreign"}""")]
    public void ProviderStateAndUnknownMessagesRemainBound(string json)
    {
        // Arrange
        ContextTokenCounter inspector = new();
        CanonicalModelItem item = Item(json);

        // Act
        bool bound = inspector.HasConnectorBoundContent([item], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(bound);
    }

    /// <summary>Default interface member сохраняет отказ стороннего inspector, а отмена не теряется.</summary>
    [Fact]
    public void DefaultInspectorIsConservativeAndBuiltInHonorsCancellation()
    {
        // Arrange
        IContextContentInspector custom = new ConservativeInspector();
        ContextTokenCounter builtin = new();
        using CancellationTokenSource canceled = new();
        canceled.Cancel();

        // Act
        bool bound = custom.HasConnectorBoundContent([], TestContext.Current.CancellationToken);

        // Assert
        Assert.True(bound);
        Assert.Throws<OperationCanceledException>(() => builtin.HasConnectorBoundContent([], canceled.Token));
    }

    /// <summary>Независимый JSON item для проверки parser без normalizing DTO.</summary>
    private static CanonicalModelItem Item(string json)
    {
        return new(JsonSerializer.Deserialize<JsonElement>(json));
    }

    /// <summary>Сторонний inspector без новой capability сохраняет прежний conservative contract.</summary>
    private class ConservativeInspector : IContextContentInspector
    {
        public bool HasOpaqueContent(IEnumerable<CanonicalModelItem> items, CancellationToken cancellationToken = default)
        {
            return true;
        }
    }
}
