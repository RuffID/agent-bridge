using System.Text.Json;
using AgentBridge.Application;
using AgentBridge.Application.Models;
using AgentBridge.Application.Ports;
using AgentBridge.Application.Results;
using AgentBridge.Configuration;
using AgentBridge.Tokenization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AgentBridge.Sub2Api.Tests.ConversationImages;

/// <summary>Фото проходит actual runner/transport и не ломает следующий turn с сохранёнными изображениями.</summary>
public class ConversationImageTests
{
    /// <summary>JSON/SSE сохраняют исходный inline image и повторно читают его в новом scope без compact/retry.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PhotoAndContinuedHistoryReachResponses(bool streaming)
    {
        // Arrange
        using Sub2ApiGenerationFixture http = new();
        Sub2ApiAutomaticCompactionTests.Fixture state = new(http.Call, true);
        DialogSnapshot initial = state.Dialog;
        state.Dialog = new(initial.Token, initial.OwnerId, initial.CreatedAtUtc, null, 0, [], null);
        const string IMAGE_URL = "data:image/png;base64,AQID";
        CanonicalModelItem photo = Item("""{"type":"message","role":"user","content":[{"type":"input_text","text":"cat eyes?"},{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""");
        const string RESPONSE = """{"status":"completed","output":[{"type":"reasoning","encrypted_content":"own-state"},{"type":"message","role":"assistant","content":[{"type":"output_text","text":"red"}]}]}""";
        List<JsonElement> sent = [];
        http.Handler.Respond = async (request, ct) =>
        {
            sent.Add(JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct)));
            return Sub2ApiCatalogFixture.Json(RESPONSE);
        };
        ServiceCollection services = state.Services(http.Gateway);
        services.AddSingleton<IContextTokenCounter>(new ContextTokenCounter(Options.Create(new TokenizationOptions
        {
            UnknownModelEstimateEncoding = "o200k_base"
        })));
        await using ServiceProvider root = services.BuildServiceProvider();
        Func<ModelStreamUpdate, CancellationToken, ValueTask>? callback = null;
        if (streaming)
        {
            callback = (_, _) => ValueTask.CompletedTask;
        }

        // Act
        AgentRunResult first;
        using (IServiceScope scope = root.CreateScope())
        {
            first = await scope.ServiceProvider.GetRequiredService<AgentRunner>().RunAsync(
                new(http.Call, [photo], [], new(1, 1, 1, TimeSpan.FromMinutes(1))), callback, TestContext.Current.CancellationToken);
        }

        ApplicationCallContext next = new(http.Call.DialogId, http.Call.OwnerId, Guid.NewGuid(), http.Call.AgentId);
        AgentRunResult second;
        using (IServiceScope scope = root.CreateScope())
        {
            second = await scope.ServiceProvider.GetRequiredService<AgentRunner>().RunAsync(
                new(next, [Item("""{"type":"message","role":"user","content":"and the fur?"}""")], [],
                    new(1, 1, 1, TimeSpan.FromMinutes(1))), cancellationToken: TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal(AgentRunStatus.Completed, first.Status);
        Assert.Equal(AgentRunStatus.Completed, second.Status);
        Assert.True(first.TerminalSaved);
        Assert.True(second.TerminalSaved);
        Assert.Null(first.LastBudgetAssessment!.TokenCount.EstimatedInputTokens);
        Assert.True(first.LastBudgetAssessment.RequiresServerValidation);
        Assert.Null(second.LastBudgetAssessment!.TokenCount.EstimatedInputTokens);
        Assert.Equal(2, http.Handler.Calls);
        Assert.Equal(2, state.Begins);
        Assert.Equal(0, state.ContextSaves);
        Assert.Equal(2, state.Dialog.Turns.Count);
        foreach (JsonElement request in sent)
        {
            JsonElement firstInput = request.GetProperty("input")[0];
            Assert.True(JsonElement.DeepEquals(photo.Content, firstInput));
            Assert.Equal(IMAGE_URL, firstInput.GetProperty("content")[1].GetProperty("image_url").GetString());
            Assert.False(request.TryGetProperty("previous_response_id", out _));
        }

        Assert.Contains("own-state", sent[1].GetProperty("input").GetRawText());
        Assert.DoesNotContain(IMAGE_URL, string.Join(" ", http.Logs.Entries));
    }

    /// <summary>Изображение не разрешает explicit foreign/binding marker на standalone gateway.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitWrongProvenanceStillFails(bool binding)
    {
        // Arrange
        using Sub2ApiGenerationFixture http = new();
        ModelConnectorProvenance marker = new("codex-lb", new string('0', 64));
        if (binding)
        {
            marker = new("sub2api", new string('0', 64));
        }

        ModelRequest request = new ModelRequest("public-model", "medium", "instructions",
            [Item("""{"type":"message","role":"user","content":[{"type":"input_image","image_url":"data:image/png;base64,AQID"}]}""")], [])
            .WithConnectorProvenance(marker);

        // Act
        ServiceResult<ModelResponse> result = await http.Gateway.GenerateAsync(http.Call, request, http.Access,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(0, http.FactoryCalls);
        Assert.Equal(0, http.Handler.Calls);
    }

    /// <summary>Создаёт независимый canonical item без изменения JSON.</summary>
    private static CanonicalModelItem Item(string json)
    {
        return new(JsonSerializer.Deserialize<JsonElement>(json));
    }
}
