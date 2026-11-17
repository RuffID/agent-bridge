# Tokenizer, настройки и Serilog

## Inline изображения и происхождение контекста

Контракт: [agent-runtime](../../openspec/specs/agent-runtime/spec.md). `IContextContentInspector.HasConnectorBoundContent` отделяет непрозрачное состояние коннектора от inline изображений пользователя; default implementation сохраняет прежнее поведение custom inspectors. Встроенный parser допускает только user input_image с JPEG/PNG/GIF/WebP base64 data URL и optional detail auto/low/high, без неизвестных/повторяющихся полей. `ContextModelGuard` и `ConnectorContextValidation` используют эту проверку для новых и сохранённых inputs. Явно переданный чужой marker по-прежнему отклоняется.

`HasOpaqueContent` и `CountAsync` не меняют бюджетную семантику: изображение не токенизируется как base64, полный estimate остаётся null. Например, «Какой цвет глаз?» с фотографией допускается при настроенной server validation и сохраняет фото для следующего turn; строгая policy не получает вымышленной оценки. Библиотека проверяет форму и base64, сервер — actual image bytes и возможность модели.

## Явный режим неизвестного окна

Клиентская адаптация03 добавляет optional `Compaction.BudgetPolicy=ServerValidationWithUnknownWindow`. Model/effort/API-доступность проверяются по объявленному каталогу; окно остаётся null, threshold — локальным ориентиром, а окончательный приём и соблюдение reserve не гарантируются клиентом. Прежние strict/ServerValidation и codex-lb settings сохраняют известное окно. Nullable DeclaredInputContextWindow и budget JSON v1/v2 описаны в [клиентском контракте03](<../Plans/sub2api-connector-2026-11-06-(completed)/03-sub2api/client-adaptation.md>); бюджетная policy сама по себе не доказывает upstream приём/identity. Sub2Api generation реализована с отдельной принятой canonical границей, compact остаётся Unsupported, connector provenance04 реализован и проверен изолированно, на PostgreSQL recovery и live JSON→restart→SSE; он не доказывает upstream identity.

## Tokenizer

Tokenizer разбивает текст на элементы словаря модели — токены — и позволяет посчитать их число. Токен может быть словом, частью слова, знаком пунктуации или частью числа. Количество символов и слов не определяет точное количество токенов.

Этап17 реализует `AgentBridge.Tokenization.ContextTokenCounter : IContextTokenCounter` через стабильную `Microsoft.ML.Tokenizers 2.0.0` с embedded `Microsoft.ML.Tokenizers.Data.O200kBase/Cl100kBase 2.0.0`. Native .NET BPE работает без сети. Прямой `Microsoft.Bcl.Memory 10.0.4` исправляет уязвимую транзитивную9.0.4 data packages ([advisory](https://github.com/advisories/GHSA-73j8-2gch-69rq)); первоначальный restore warning и результаты записаны в этапе17 (история Git).

AgentBridge использует tokenizer, соответствующий известной кодировке выбранной модели, через `IContextTokenCounter`. Подсчёт учитывает сериализуемые инструкции, сообщения, описания инструментов и текстовые результаты. Для модели без проверенного соответствия кодировки нельзя выдавать произвольный tokenizer за точный счётчик.

Видимое число токенов tokenizer не раскрывает содержимое непрозрачного reasoning/compaction и не определяет точную стоимость изображений. При расчёте полного контекста учитываются доступные серверные сведения и запас бюджета. Подсчёт видимого текста и итоговый входной бюджет различаются в возвращаемых данных.

На этапе18 после Completed compact пересчитывается полный candidate request с фиксированными transient вкладами. Валидное opaque окно с unknown estimate сохраняется с UnknownBudget и остановкой; generation по-прежнему требует отдельный guard. В одном вызове разрешено не более MaxPasses; known non-reduction не сохраняет кандидат. Последующие обращения могут снова вызвать сценарий. [Фактический API18](18-context-compaction.md).

Если рабочее окно не укладывается в допустимый входной бюджет, библиотека сообщает явную невозможность отправки. Она не скрывает превышение и не обрезает произвольно обязательные инструкции или связку инструмента с результатом.

## Проектируемые контракты

Этап13 реализует независимые IIndividualModelKeySource/IModelAccessResolver/IModelCatalog/IModelSettingsReader, ModelCapabilities/ModelCatalogSnapshot/ModelSettingsSnapshot и ModelSelectionValidator. [Точные API, бюджет и безопасные ошибки](13-model-catalog-and-keys.md). Offline tokenizer и guard реализованы17; сохранение выбора конкретного диалога и безопасный статус реализованы21: [API и ограничения](21-settings-and-dialog-status.md).

`IContextTokenCounter.CountAsync(ModelRequest, CancellationToken)` получает весь prepared ModelRequest. `ContextTokenCount` разделяет KnownTokens, nullable EstimatedInputTokens и HasOpaqueContent. Реализация17 доступна через `AddAgentBridgeTokenization`; [фактические порты](09-application-ports.md). AgentSettingsSnapshot/AgentSettingsService/DialogStatus реализованы21. Counter также предоставляет model-independent IContextContentInspector для проверки формы opaque, без обращения к BPE mapping.

### Проверенный exact mapping и источники

Все перечисленные источники прочитаны **2026-10-04**; mapping не является каталогом доступности. Actual catalog/effort/InputContextWindow всё равно проверяются отдельно по13. Настройка обязательной default model у приложения не заменяется.

| Exact ID | Encoding | Подтверждение |
| --- | --- | --- |
| `gpt-5`, `gpt-4.1`, `gpt-4o`, `o1`, `o3`, `o4-mini` | `o200k_base` | Прямые MODEL_TO_ENCODING entries OpenAI tiktoken0.12.0 |
| `gpt-5.5` | `o200k_base` | Точный existing Telegram default, official tiktoken main family rule gpt-5 (проверка 2026-10-08) |
| `gpt-5.6-sol`, `gpt-5.6-terra`, `gpt-5.6-luna` | `o200k_base` | Точные модели local codex-lb, тот же official tiktoken main family rule gpt-5 (проверка 2026-10-09) |
| `gpt-4`, `gpt-3.5-turbo` | `cl100k_base` | Прямые MODEL_TO_ENCODING entries того же source |

[OpenAI model.py, release0.12.0](https://github.com/openai/tiktoken/blob/0.12.0/tiktoken/model.py), SHA256 UTF-8 source `779ee48b1b24b08bfa5444a77558ef9860518fc2eb485180c14095e7166dc519`. Прочитан также actual main: прямые entries совпадают. Prefix resolver намеренно не используется: source прямо отмечает, что prefix способен принять несуществующий ID. Без явного оценочного режима ID вне builtin карты остаётся Unsupported, пока приложение не задаст точное соответствие в TokenizationOptions.ModelEncodings. Другой регистр/suffix не наследуют подтверждённую кодировку автоматически. Это ограничение локального tokenizer, а не утверждение о недоступности модели сервером.

При внедрении Telegram consumer 2026-10-08 добавлен exact gpt-5.5, чтобы сохранить существующую default model. [Official model page](https://developers.openai.com/api/docs/models/gpt-5.5) подтверждает модель; actual local codex-lb model_registry.py также содержит её. Official tiktoken main model.py задаёт `MODEL_PREFIX_TO_ENCODING["gpt-5"] = "o200k_base"` и применяет его к этому имени; snapshot SHA256 UTF-8 `600f26902d1cf6a1a5f54e37be988b3e0d911f1ff17ba7060bb361f9b5295521`. Эта проверка расширяет конечную literal карту одним именем, а не runtime prefix fallback; gpt-5.5-FAKE и прочие suffix по-прежнему Unsupported. Live доступность/effort/window остаются проверкой каталога, словари не изменены. Fixed BPE vectors и bot actual DLL tests проходят с gpt-5.5.

2026-10-09 добавлен exact `gpt-5.6-sol`: отсутствие этого ID в карте приводило к безопасному Unsupported до generation при выборе модели в Telegram. Повторно прочитан [official tiktoken main model.py](https://github.com/openai/tiktoken/blob/main/tiktoken/model.py), SHA256 UTF-8 `600f26902d1cf6a1a5f54e37be988b3e0d911f1ff17ba7060bb361f9b5295521`: правило семейства gpt-5 подтверждает `o200k_base`. ID и medium effort присутствуют в local codex-lb registry и сохранённом каталоге `scripts/traffic_analysis/catalogs/codex-models-20260911.json`; это не подтверждение текущей доступности production. Official model page при этой проверке недоступна (HTTP403); основание encoding — исходник tiktoken. Добавлен только этот literal ID, без prefix/case/suffix fallback; словари и правила opaque budget не меняются.

### Дополнительные exact соответствия приложения

Builtin карта дополнительно содержит точные `gpt-5.6-terra` и `gpt-5.6-luna` по тому же проверенному правилу gpt-5 tiktoken. Для GPT-6/6.1 соответствие не объявляется подтверждённым: применяется только явно включённый оценочный режим ниже.

`TokenizationOptions.ModelEncodings` добавляет точные ID моделей к builtin карте. `AddAgentBridge(configuration, httpClientFactory)` через existing core options binding читает optional `AgentBridge:Tokenization:ModelEncodings`. Например, ниже явно задано уже встроенное совпадающее соответствие; для нового ID оператор добавляет аналогичную запись только после подтверждения его кодировки:

```json
{
  "AgentBridge": {
    "Tokenization": {
      "ModelEncodings": {
        "gpt-5.6-sol": "o200k_base"
      }
    }
  }
}
```

Без фасада после `AddAgentBridgeConfiguration(agentBridgeSection)` вызывается `AddAgentBridgeTokenization()`. Программный overload `AddAgentBridgeTokenization(Action<TokenizationOptions>)` настраивает тот же словарь; compile-only пример — `Consumer/StrictConfigurationRegistration.AddConfirmedModelEncoding`. Parameterless `ContextTokenCounter()` по-прежнему использует только builtin IDs; constructor `ContextTokenCounter(IOptions<TokenizationOptions>)` принимает дополнения и выполняет ту же проверку.

Допустимы только `o200k_base`/`cl100k_base`, уже поставляемые embedded пакетами. Отсутствующий/пустой раздел сохраняет прежнее поведение. Mapping exact/ordinal, без prefix/case/suffix fallback. Совпадающая запись builtin допустима, другая кодировка builtin запрещена. Пустой/обрамлённый пробелами ID, unknown encoding, scalar/nested вместо string→string mapping отклоняются safe options/startup validation с path/code без исходных значений. Наличие карты не разрешает модель, effort или бюджет: live каталог проверяет их отдельно. Правильность кодировки дополнительной модели подтверждает приложение; библиотека не получает её из каталога и не угадывает.

Singleton counter копирует валидную карту при создании с ordinal comparer. Config reload и дальнейшая мутация options не меняют уже работающий counter; оператор перезапускает приложение после изменения. При новой модели с имеющейся кодировкой DLL пересобирать не нужно; новый tokenizer или другой протокол требуют отдельного развития библиотеки. Custom IContextTokenCounter сохраняется через TryAdd.

Проверка 2026-10-09: 518 isolated core tests, включая 16 новых TokenizationConfigurationTests, и 128 isolated Telegram consumer tests пройдены, 0 failed/skipped. Core/bot compile-check, locked restore бота и штатная Release-подготовка пяти SDK variants успешны без предупреждений/ошибок. Actual binary facade/Runner/offline BPE проходит model ID вне builtin карты с обеими кодировками. Пять внешних DLL/NuGet consumers (SQL Server win-x64/linux-x64/linux-arm64, SQLite/PostgreSQL win-x64) с новым программным примером собраны вне repo, locked restore успешен; методы не исполнялись. HTTP/БД/host/Docker/deployment не запускались, Linux native runtime не проверен.

[OpenAI openai_public.py0.12.0](https://github.com/openai/tiktoken/blob/0.12.0/tiktoken_ext/openai_public.py), SHA256 source `954392738e60d0fb6dca1dad80872efc47c8e2733babecbbf0a23970ed66c2cb`, фиксирует canonical словари:

- cl100k SHA256 `223921b76ee99bde995b7ff738513eef100fb51d18c93597a113bcffe865b2a7`;
- o200k SHA256 `446a9538cb6c348e3516120d7c08b09f57c36495e2acfffe59a5bf8b0cfb1a2d`.

NuGet package nuspec связывает2.0.0 с machinelearning commit `efefa92f4486a43047c5b47618885a71bf7f0967` (release v5.0.0). [Pinned TiktokenTokenizer.cs](https://github.com/dotnet/machinelearning/blob/efefa92f4486a43047c5b47618885a71bf7f0967/src/Microsoft.ML.Tokenizers/Model/TiktokenTokenizer.cs), SHA256 `61c369f8d2d3198f33134865b0a1c2c5b021d888b134003d2e066188926a815f`, подтверждает regex и resource names. Factory использует именно эти regex с `RegexPreTokenizer(..., specialTokens:null)` и `TiktokenTokenizer.Create` без normalization/special tokens. Например literal `<|endoftext|>` — 7 ordinary токенов в обеих кодировках, не служебный токен протокола.

Factory зависит от pinned layout `cl100k_base.tiktoken.deflate`/`o200k_base.tiktoken.deflate` в соответствующих Data assemblies. [Pinned TokenizerData.targets](https://github.com/dotnet/machinelearning/blob/efefa92f4486a43047c5b47618885a71bf7f0967/eng/TokenizerData.targets) добавляет `Capacity:` header, удаляет ranks (rank = номер строки), затем deflate. Изолированный тест пропускает header, восстанавливает canonical token/rank строки с LF и проверяет оба OpenAI hashes. Прямой hash compressed или stripped bytes не равен hash canonical словаря. Missing resource/package, regex timeout и прочие неожиданные ошибки не скрываются fallback. При обновлении package необходимо повторить source/layout/regex/vocabulary checks.

[Pinned LruCache.cs](https://github.com/dotnet/machinelearning/blob/efefa92f4486a43047c5b47618885a71bf7f0967/src/Microsoft.ML.Tokenizers/Utils/LruCache.cs), SHA256 `e04fbd92732ceafb36f0d63d78018d303b0c42a62a98074943b0f3e9661c8fc4`: TryGetValue/Add используют `lock(SyncObj)`. CountTokens хранит рабочие данные в locals; vocab/decoder после построения читаются. Factory публикует два экземпляра через thread-safe Lazy, PayloadCount создаётся на вызов. Singleton reuse дополнительно проверен8 bounded concurrent workers; это не throughput benchmark.

### Подсчёт и оценка

KnownTokens — сумма BPE counts известных payload: Instructions, строковый message content либо input_text/output_text/refusal, function name/arguments, строковые/текстовые function results, tool name/description и вся JSON schema. Tool schema включает названия/описания/числа/default/enum, даже неизвестные schema keywords как обычные JSON данные. `parameters.text` (формат/JSON schema) и `tool_choice` также учитываются; input controls сохраняются для framing. Model ID/effort и transport controls parallel_tool_calls/include/service_tier/truncation/prompt_cache_key/reasoning.summary не объявляются input текстом. Guard не заменяет shape/support validation адаптера.

Если весь input известен, EstimatedInputTokens — max(KnownTokens, BPE(serialized instructions/input/tools/input parameters)) с compact JSON и неэкранированным Unicode. JSON framing включает structural/role/идентификационные поля только в оценке. Сумма отдельных payload BPE counts не является точным числом единого серверного input. Это локальная оценка без доказанного верхнего предела; сервер может считать иначе. [Официальная OpenAI Counting tokens](https://developers.openai.com/api/docs/guides/token-counting) прямо описывает ограничения local tiktoken для images/files/tools/schemas. Endpoint server count здесь не вызывается и не реализуется.

Encrypted reasoning/compaction, multimodal/file parts, unknown item/field/control/role, непустые annotations/logprobs и continuation дают HasOpaqueContent=true/EstimatedInputTokens=null. Известный текст остаётся доступным в KnownTokens. Base64, image/file IDs и encrypted data не токенизируются как скрытая модельная информация. Unknown data сохраняются в исходном request, не удаляются/не переписываются. Server usage прошлой генерации не выдается за оценку нового prepared request. Для opaque estimates новый контракт не вводится.

`ModelContinuation` — metadata, а не input item: например bound previous_response_id может дополнить новый input скрытой server history. Даже если local request уже содержит историю, counter не доказывает отсутствие дополнительного upstream state; поэтому continuation ID не прибавляется к KnownTokens, estimate=null. Пустой/неподдержанный metadata object также не является доказательством известного полного бюджета. Без continuation полностью текстовый request допускает framing estimate.

Caller cancellation проверяется до работы, между items/parts/controls, до/после каждого библиотечного BPE и перед возвратом. Синхронный BPE/JSON serialization одного большого payload нельзя прервать посередине; отмена наблюдается после него. Известные vectors regression: `Привет` =3 cl100k/2 o200k, `я` =1, `2 + 2 = 4` =7, `{"a":1}` =5; tokenizer не заменён character heuristic.

### Модели без подтверждённой кодировки

`AgentBridge:Tokenization:UnknownModelEstimateEncoding` — optional строка `o200k_base`/`cl100k_base`, default null. Она выбирает BPE словарь для приблизительной оценки моделей без builtin/configured exact mapping. Это не утверждение, что выбранная модель использует этот словарь. Подтверждённые соответствия имеют приоритет; `ContextTokenCount.IsApproximateEncoding=true` отличает приблизительные KnownTokens/EstimatedInputTokens от confirmed encoding. Opaque, мультимодальные данные и continuation сохраняют null full estimate.

Для бота настройка `UnknownModelEstimateEncoding="o200k_base"` используется вместе с existing `Compaction.BudgetPolicy="ServerValidation"`. Catalog model/effort/input window и local reserve/budget guards продолжают работать. Отсутствующий catalog ID не становится доступным. Приблизительная оценка управляет автоматическим порогом compact; кандидаты проверяются и сохраняются прежним save-before-activation путём, исходная история не удаляется. Окончательный приём бюджета решает upstream; возможны отклонения оценки от фактического подсчёта. Это не точный серверный preflight и не retry при переполнении.

Strict RequireLocalEstimate отклоняет approximate encoding до внешнего compact/generation и до candidate save, включая force. Public ContextBudgetAssessment не разрешает скрывать приблизительность без RequiresServerValidation. Status сохраняет IsApproximateEncoding и strict ContextError. AgentRunResult.LastBudgetAssessment содержит только последнюю успешную проверку generation input; перед новым шагом сбрасывается, поэтому после отказа нового guard прежняя оценка не выдаётся за текущую. Наличие assessment не доказывает dispatch или серверный приём.

Scalar shape/encoding проверяются options/startup/direct constructor без исходных значений. Настройка копируется при создании singleton и меняется через перезапуск. Новые ID, подтверждённые динамическим каталогом, не требуют обновления DLL из-за отсутствия exact tokenizer mapping при включённом оценочном режиме. Новые протоколы/типы содержимого и реальная доступность аккаунта остаются самостоятельными ограничениями.

Проверка оценочного режима 2026-10-09: core compile-check и 542 isolated tests успешны, 0 warnings/errors/failed/skipped. Штатный Prepare-DeliveryTests.ps1 пересобрал пять Release SDK variants и DLL/NuGet bundles; 23 файла SQL Server bundle скопированы в Telegram libs с совпадающим SHA256. Bot locked restore, compile-check и 140 isolated tests успешны, включая actual binary dispatch всех семи sol/astra/luna/terra ID и future-test-model из fake catalog, safe approximate flags, catalog/effort/strict отказы, auto compact без удаления истории и следующий opaque ход. Приложение/БД/реальные API/Docker/deployment и Linux native runtime не запускались; кодировки GPT-6 и account entitlement не подтверждаются этими тестами.

### Public guard и подключение

`AgentBridge.Application.ContextBudgetGuard(IContextTokenCounter)` предоставляет `CheckAsync(ModelRequest request, ModelSettingsSnapshot settings, CancellationToken cancellationToken = default)` → `ServiceResult<ContextBudgetAssessment>`. Exact request model/effort должен совпасть с settings; public snapshot повторно проходит ModelSelectionValidator с его budget policy. В прежнем default RequireLocalEstimate guard требует положительный InputContextWindow и полную оценку; при estimate > window-reserve возвращает safe Rejected (без overflow), при estimate=null — Unsupported. ServerValidation разрешает неизвестную opaque оценку с проверкой KnownTokens+reserve против известного окна. Только ServerValidationWithUnknownWindow одновременно в snapshot и guard разрешает null окно; assessment сохраняет null и RequiresServerValidation=true. Counter failure передаётся тем же ServiceError; поздняя отмена не заменяет failure, после success отмена проверяется.

Успех содержит count до резерва, nullable DeclaredInputContextWindow, резерв и `ThresholdReached = estimate >= threshold` (при разрешённой неизвестной оценке — по KnownTokens). Для известного окна равенство estimate+reserve==window допустимо **по локальной оценке**, не гарантирует приём сервером. Assessment constructor защищает положительный known window, nonnegative reserve<=window и известную estimate в пределах бюджета; unknown window требует явной серверной проверки и не обещает соблюдения резерва. Legacy int getter окна отказывает при null. Достижение threshold не запускает compact18. При overflow guard не обрезает instructions/history/tools.

```csharp
using AgentBridge.Application;
using AgentBridge.Application.Models;
using AgentBridge.Application.Ports;
using AgentBridge.Application.Results;
using AgentBridge.Configuration;
using Microsoft.Extensions.DependencyInjection;

services.AddAgentBridgeTokenization(); // after configuration/catalog registrations приложения
// preparedRequest — результат ContextBuilder, settings — успешный snapshot IModelSettingsReader.
IContextTokenCounter counter = serviceProvider.GetRequiredService<IContextTokenCounter>();
ServiceResult<ContextTokenCount> counted = await counter.CountAsync(preparedRequest, cancellationToken);
ContextBudgetGuard guard = serviceProvider.GetRequiredService<ContextBudgetGuard>();
ServiceResult<ContextBudgetAssessment> checkedBudget = await guard.CheckAsync(preparedRequest, settings, cancellationToken);
```

TryAdd singleton counter/transient guard сохраняет явные регистрации приложения и повторный вызов не дублирует services. Регистрация не вызывает tokenizer/HTTP/DB и не запускает host. Guard вызывается явно приложением либо AgentRunner20 для полного prepared request; прямой gateway этапов14–15 не требует его автоматически. Например request с новым коротким текстом и длинной schema может выйти за лимит; изображение или continuation с тем же текстом у встроенного offline counter возвращает известную часть, но guard отказывает из-за null estimate. Независимый IContextTokenCounter/ContextTokenCount сохраняет возможность обоснованной полной оценки приложения при HasOpaqueContent=true: guard проверяет estimate, а не требует false opaque. Новый источник такой оценки на17 не реализуется. [Нормативные требования](../../openspec/specs/agent-runtime/spec.md), [контекст решения](../../openspec/specs/agent-runtime/context.md).

| Тип | Обязанность |
| --- | --- |
| `AgentSettingsSnapshot` | Безопасное представление модели, effort и лимитов |
| `AgentSettingsService` | Чтение и изменение выбора модели/effort с проверкой каталога |
| `DialogStatus` | `CreatedAtUtc`, `ExpiresAtUtc`, объём, размер контекста, состояние и предупреждения |
| `IModelAccessResolver` (реализован этапом 13) | Индивидуальный ключ приложения или общий только при null, без повторов после ошибки |
| `IContextTokenCounter` | Подсчёт по tokenizer и раздельное представление известного/непрозрачного бюджета |

Приоритет effort: override запроса, затем сохранённый выбор конкретного диалога, затем default приложения. Итог проверяется по доступной модели и политике ключа. AgentRunner атомарно фиксирует TurnModelSettings при BeginWithSettingsAsync; отдельная версия DialogSettings не меняет token активного хода. [Смена модели и проверка opaque](21-settings-and-dialog-status.md).

Авторизация на чтение настроек и смену модели определяется приложением. Контракт чтения не возвращает секреты. `IIndividualModelKeySource` принадлежит приложению; `IModelAccessResolver` не сохраняет ключ внутри диалога.

## Serilog

Логирование выполняется через Serilog, подключённый приложением к `Microsoft.Extensions.Logging`. На этапе 03 фактически доступна основа `AgentBridge.Diagnostics` в ядре: `AgentBridgeDiagnostics` получает `ILogger<AgentBridgeDiagnostics>` и создаёт наблюдения операций. Подключение будущих AgentRunner, HTTP и EF-инфраструктуры остаётся соответствующим этапам. Нормативный источник: [agent-runtime](../../openspec/specs/agent-runtime/spec.md); назначение и ограничения: [контекст](../../openspec/specs/agent-runtime/context.md#реализованная-основа-диагностики).

Библиотека не заменяет global logger приложения и не выбирает самостоятельно файлы логов. Sinks, уровни, обогащение и срок хранения логов задаёт приложение.

### Регистрация приложения

`AddAgentBridgeDiagnostics` регистрирует стандартную инфраструктуру Microsoft.Extensions.Logging и singleton-службу диагностики через TryAdd. Повторный вызов не дублирует службу, существующие ILoggerFactory, провайдеры и фильтры сохраняются. Без провайдера диагностика разрешается из DI, но вывод не создаётся. В production подключён Microsoft.Extensions.Logging `10.0.3`; пакет Serilog принадлежит приложению.

Фрагмент composition root, в котором `services` и уже настроенный `applicationLogger` принадлежат приложению. Для `AddSerilog` приложение подключает Serilog.Extensions.Logging; изолированная проверка выполнена с версией `10.0.0` и Serilog `4.3.0`:

```csharp
using AgentBridge.Configuration;
using AgentBridge.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

services.AddLogging(logging => logging.AddSerilog(applicationLogger, dispose: false));
services.AddAgentBridgeConfiguration(agent => agent.MaxToolSteps = 5);
services.AddAgentBridgeDiagnostics();
```

`dispose: false` сохраняет владение Serilog logger у приложения: оно освобождает logger после своих потребителей. Выбор sinks и создание logger здесь не показаны, поскольку их политика зависит от приложения. Присваивание `Serilog.Log.Logger` для AgentBridge не требуется.

### Доступная диагностика

Публичная граница — `AgentBridgeDiagnostics.BeginOperation(AgentBridgeOperation, Guid, CancellationToken, CancellationToken)` и возвращаемый `AgentBridgeDiagnosticOperation`. Наблюдение не исполняет делегаты, не создаёт таймер, не управляет отменой и не перехватывает исключения. Нет автоматического успешного Dispose. Владелец явно вызывает `Complete()` или `Fail(Exception)` ровно один раз; повторное завершение даёт InvalidOperationException без второй записи.

Пример наблюдения уже реализованной проверки options после построения обычного DI-контейнера приложением. Это явный вызов приложения, а не автоматически подключённая диагностика options:

```csharp
AgentBridgeDiagnostics diagnostics = serviceProvider.GetRequiredService<AgentBridgeDiagnostics>();
AgentBridgeDiagnosticOperation observation = diagnostics.BeginOperation(
    AgentBridgeOperation.ConfigurationValidation, Guid.NewGuid());
try
{
    serviceProvider.GetRequiredService<IStartupValidator>().Validate();
}
catch (Exception error)
{
    observation.Fail(error);
    throw;
}

observation.Complete();
```

Закрытый `AgentBridgeOperation` содержит ConfigurationValidation, ModelRequest, ContextCompaction, ToolExecution, DialogStorage и DatabaseMaintenance. Наличие имени не реализует соответствующий сценарий. Произвольные operation names, URL, configuration objects, status text и содержимое сообщений API не принимает. Пустой GUID и неизвестный enum отклоняются до создания наблюдения.

Итоговое событие `EventId = 4100`, `Name = AgentBridgeOperationCompleted`, категория `AgentBridge.Diagnostics.AgentBridgeDiagnostics`:

| Поле | Содержимое |
| --- | --- |
| `Operation` | Имя из закрытого enum |
| `OperationId` | Новый GUID для каждого наблюдения |
| `CorrelationId` | Переданный непустой GUID, общий для связанных операций |
| `Status` | Succeeded, Failed, Canceled или DeadlineExceeded |
| `ErrorCode` | None, UnexpectedFailure, UnattributedCancellation, CallerCanceled или DeadlineExceeded |
| `DurationMs` | Число миллисекунд, измеренное монотонным Stopwatch |

Стандартный `{OriginalFormat}` хранит шаблон Microsoft.Extensions.Logging; Serilog provider также добавляет SourceContext/EventId. Объект Exception всегда отсутствует в событии, даже при ошибке. `Fail` проверяет только принадлежность к OperationCanceledException: Message, ToString, Data, InnerException, имена пользовательских типов, URL и значения настроек не читаются и не форматируются. Ошибка возвращается или повторно выбрасывается самим владельцем; диагностика не заменяет исходное исключение.

### Caller cancellation и локальный deadline

`BeginOperation` получает исходный caller-токен и отдельный токен локального deadline. Для выполнения будущего HTTP допустим linked token, но для диагностической классификации передаются именно два исходных источника. Один cancelable token для обеих причин отклоняется. Диагностика не может распознать происхождение произвольно переданного linked token: соблюдение этого контракта лежит на владельце операции.

| Наблюдаемый результат | Статус / код | Уровень |
| --- | --- | --- |
| Подтверждённый успех (`Complete`) | Succeeded / None | Information |
| OperationCanceledException, caller отменён, включая одновременный deadline | Canceled / CallerCanceled | Information |
| OperationCanceledException, только локальный deadline отменён | DeadlineExceeded / DeadlineExceeded | Warning |
| OperationCanceledException без подтверждённого исходного источника | Failed / UnattributedCancellation | Error |
| Любая другая ошибка, включая TimeoutException | Failed / UnexpectedFailure | Error |

Поздняя отмена не переименовывает подтверждённый успешный результат. Обычная ошибка не становится отменой из-за сработавшего токена. Если будущий адаптер имеет отдельный явный контракт timeout, его сопоставление проектируется вместе с адаптером; одно имя исключения сейчас не выдаётся за доказанную причину.

### Проверенная граница и ограничения

18 новых изолированных проверок через DI/diagnostics проверяют структуру, длительность, корреляцию, отсутствие секретов в state/тексте/Exception, фильтры и фабрику приложения, раздельную отмену, повторное завершение и реальные события Serilog provider с sink в памяти. Вместе с прежними проверками настроек прошли 36 тестов ядра. Команды и результаты: этап 03 (история Git).

За свои ambient scopes, enrichers и журналы других компонентов отвечает приложение: события AgentBridge не очищают сторонний pipeline. Здесь нет режима вывода содержимого и фиктивных интеграций агента. AgentRunner, HTTP, хранилище и тестирование их реальных операций не реализованы на этапе 03.

По умолчанию журнал содержит безопасные идентификаторы корреляции, operation, status/code и длительность. На этапе 04 в HttpClientLibrary реализован согласованный None/opt-in JsonStructure: только структура HTTP-ошибки без исходных имён и значений. Текст содержимого и sanitizer не поддерживаются. Raw error details не логируются. Библиотека проверена отдельно; транспорт AgentBridge реализован13–15/18 и проверен через actual HttpClientLibrary/fake handler; live HTTP не подтверждён. Фактические события и transport error contract: [HTTP-контракт](03-http-and-codex-lb.md).

Связанные документы: [настройки приложения](<../Business logic/05-application-configuration.md>), [модели и состояние](<../Business logic/06-models-and-status.md>).
