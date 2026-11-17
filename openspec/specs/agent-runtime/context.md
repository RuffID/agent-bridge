# Контекст проекта AgentBridge

## Inline фотографии пользователя

Контракт [agent-runtime](spec.md) разделяет connector-bound происхождение и неизвестный token budget. Встроенный ContextTokenCounter предоставляет HasConnectorBoundContent для provenance/model guards; прежний HasOpaqueContent остаётся бюджетной классификацией. Например, новый user input с JPEG data URL допускается, сохраняется и повторно отправляется со следующим вопросом, но его полная стоимость токенов остаётся неизвестной. Reasoning/compact state, файлы, remote URLs, неизвестные и повторяющиеся поля не получают доверия от фотографии. Сторонний inspector по умолчанию сохраняет прежнюю консервативную проверку.

Изображение не декодируется библиотекой, сервер подтверждает формат и фактическую vision-возможность выбранной модели. Никакие provenance markers для фото не создаются, бюджетная policy и запреты sub2api compact не меняются. Изолированные проверки ядра, actual Sub2Api и actual DLL потребителя прошли; live Telegram/upstream не проверялись. Связанные изменения: [библиотека](../../changes/support-inline-user-images/tasks.md), `TelegramCodexRelayBot/openspec/changes/support-conversation-photos/`.

## PostgreSQL и восстановленный SQL Server

SQL Server восстановлен выборочно из родителя cbc6a46: отдельный provider, прежние migrations, ordinal owner, backup options и bounded history. PostgreSQL и его bounded policy сохранены; SQLite=0 не поддерживается. Приложение явно подключает нужный модуль и выбирает PostgreSql=1 либо SqlServer=2; отсутствие/неизвестный выбор отклоняется до I/O. Схемы, migration IDs и содержимое generated SQL Server артефактов сохранены; snapshots лежат непосредственно в `Migrations`. Новые бинарные комплекты и потребители требуют пересборки; перенос данных не выполняется.

Например: `AddAgentBridgeSqlServer()` → `Database.Provider=SqlServer` → `AddAgentBridge(...)`. Ограниченная история подключается через `AddAgentBridgeSqlServerBoundedHistory(...)`; PostgreSQL использует собственную аналогичную регистрацию. SQL Server maintenance требует серверный backup directory и retention без pg_dump; операции запускает приложение. Ниже сохранены исторические результаты прежних этапов; они не подтверждают текущую сборку/БД/runtime. [Восстановление](../../changes/restore-sql-server/context.md), [требования](spec.md), [SQL Server API](../../../Documentation/Technical%20documentation/12-sql-server-provider.md), [PostgreSQL API](../../../Documentation/Technical%20documentation/12-postgresql-provider.md).

## Коннектор sub2api

[Принятый объём, причины ограничений, пример продолжения и evidence](sub2api.md) описывают отдельный connector bundle, явное неизвестное окно, полный JSON/SSE контекст без compact и единственный новый формат сохранённых отчётов. Нормативные требования находятся в [main spec](spec.md).

## Обновление EFCoreLibrary 0.0.9

Регистрация обслуживания вызывается без аргумента режима: `services.AddAgentBridgeDatabaseMaintenance(backup);`. Прежний enum удалён из зависимости; приложения удаляют его аргумент и пересобираются. Единственного исполнителя, остановку writes/DDL/других экземпляров по-прежнему обеспечивает приложение. Для PostgreSQL приложение явно задаёт pg_dump, каталог и retention резервных копий. [Требования](spec.md), [текущий API](../../../Documentation/Technical%20documentation/06-database-maintenance.md).

## Руководство потребителя и завершение00–25

Вход для внедрения — [руководство25](../../../Documentation/Technical%20documentation/25-usage-guide.md), проверяемые исходники — tests/Delivery/Consumer. Примеры DI/options, keys, tools, создания/run, model selection, status и bounded cleanup скомпилированы вне репозиториев с обоими DLL-комплектами24, без project/package references; методы не исполнялись. Приложение предоставляет авторизацию owner/agent, secret store, ordered providers, scoped бизнес-данные, logging и управляемый HttpClient без retry/смены ключа.

Например: авторизованный owner создаёт диалог с fixed expiry → выбирает exact model/effort по каталогу своего доступа → отправляет только новый canonical input в новый turn → UI проверяет Status/TerminalSaved и показывает ExpiresAtUtc → отдельное расписание вызывает один bounded cleanup. Ожидаемые ошибки остаются typed; unknown acknowledgement и existing turn не разрешают replay. Opaque compatibility требует доказательного порта приложения, nullable full budget не заменяется known count.

Карта evidence00–25 (история Git) сохраняет датированные проверки и первоначальные ошибки, не суммирует пересекающиеся suites. Реализация первоначального плана завершена в этих границах; этап25 принят координатором, локальная фиксация manifest36 разрешена. Full hash итогового коммита сообщается отдельно и доступен в Git history. Runtime/native loading kit, IDE presentation, другие RID/Release/AOT и live upstream не подтверждены. OpenSpec CLI отсутствует, validation невыполнена; changes остаются неархивированными. Это ограничение закрытия workflow, а не новая возможность продукта.

## Автономная поставка этапа24

После принятого commit23 `7e9d533d80393bd85b08e1b17567038e12ec8a16` пользователь снял паузу для24, а в чате координатора поручил проверить24 и продолжить25; координатор независимо принял24. [Change24](../../changes/dll-delivery/context.md) и [технический состав](<../../../Documentation/Technical documentation/24-dll-delivery.md>) описывают .NET10/win-x64 комплекты SQLite/PostgreSQL. Общая EF assembly статически зависит от обоих providers/maintenance: например, SQLite-комплект содержит Npgsql, но только SQLite migrations. Удалять невыбранные статические зависимости вручную нельзя.

Комплект содержит39 managed DLL,35 XML и native SQLite x64; стандартный SDK разрешает единую dependency closure, служебная aggregation DLL не поставляется. Binary consumer скопирован за пределы репозиториев: ссылки только на комплект и .NET reference pack, без ProjectReference/PackageReference. XML остаётся generated: inheritdoc связан с интерфейсом через metadata, но не развёрнут в текст для произвольной IDE. Внешние pg_dump/pg_restore и .NET runtime предоставляет приложение; подключение DLL не обслуживает БД.

Два compile-check и8 isolated PE/XML cases успешны. Эти проверки не исполняют DI, HTTP, EF, BPE, native engine или dump и не заменяют runtime evidence23. На историческом checkpoint24 локальный commit manifest24 был разрешён; он выполнен как495e2b857bc36171ce97b82eb0fef77eeac593ea. На тот момент25 ещё не был поручен; актуальный checkpoint принятого25 приведён выше. CLI OpenSpec отсутствует; static main/delta review не является CLI validation, change не архивирован.

## Сквозная проверка этапа23

[Change23](../../changes/cross-component-verification/context.md) соединяет существующие public runner/transport/BPE/storage без изменения production-контрактов. Например, два завершённых шага с одинаковым call_id остаются двумя попытками, а повтор TurnId новым root не повторяет действие даже после потери acknowledgement. Compact сохраняет только terminal prefix; opaque окно принимается, но unknown full estimate блокирует generation.

Матрица, текущие версии, точные команды, DB/backup evidence и передача следующему координатору — отчёт23 (история Git). Этап23 принят и закоммичен7e9d533d80393bd85b08e1b17567038e12ec8a16. SQLite/PostgreSQL выполнялись на собственных разрешённых ресурсах; HTTP оставался scripted handler через actual HttpClientLibrary. Это не live compatibility, не реальный network fault и не подтверждение SQL Server/MySQL. Историческая пауза после23 снята только для24, текущий статус выше. OpenSpec CLI отсутствует, change не архивируется.

## Полный ход агента этапа20

Baseline19 принят/закоммичен de58342f5c80e46279e1d7b59fe0665c893c5d4b. Реализован public AgentRunner20: fixed owner/version/settings/access, providers один раз, compact/full guard/model/tools и короткие scopes. [API](<../../../Documentation/Technical documentation/20-agent-turn-orchestration.md>), [change rationale](../../changes/agent-turn-orchestration/context.md), команды/evidence/manifest (история Git). Этап20 принят и закоммичен95c28fae3773efa9e8e4d0281282340f5ac9e6c0. Историческая пауза после20 снята пользователем; этапы21–23 затем выполнены и приняты. Актуальная граница24/25 описана выше.

Durable попытки сохраняются отдельной versioned nullable text-колонкой ModelSteps.ToolAttemptsJson, а не в canonical payload/envelope. Исторический null означает отсутствие журнала, но existing TurnId никогда автоматически не replay. Например, Started stepA/position2/call(x) после crash запрещает повтор handler; completed новая пара call(x) в stepB/position1 допустима. Root guards и parent-aware keys сохраняют owner/dialog/incarnation/turn/step, AgentId/position записываются явно. Start transaction завершается до handler, outcomes и confirmed outputs принимаются атомарно. Unknown остаётся без output и блокирует known pair context.

Access resolves один раз; actual settings reader проверяет каталог pinned доступом, старый user reader даёт Unsupported без fallback. Successful compact token/window захватываются до позднего exception/OCE; fail/unknown writes блокируют refresh/retry. Primary и Dispose errors scopes сохраняются вместе. При поздней отмене terminal save допустим Canceled run с уже accepted Turn.Completed/TerminalSaved=true: terminal не переписывается.

SQLite/PostgreSQL evidence20 относится к actual EFCoreLibrary0.0.5, isolated gateway/counter doubles не доказывают live HTTP/server budget. Test lost acknowledgement после реального commit — управляемый отказ подтверждения, не network fault. Новые migrations разрешены двумя точными командами пользователя; existing initial migrations не регенерированы. Down удаляет journal, сохраняя canonical rows и запрет replay turn. OpenSpec CLI отсутствует, validation/archive не выполнены.

## Инструменты этапа19

Пауза после18 снята отдельным поручением нового координатора только для последовательного блока19–23. Checkpoint18 — 73045a151b6b48accd0fece98f75858c5336a16c. Этап19 реализует explicit registry/executor и принят координатором; локальный коммит manifest36 разрешён; этап20 не начат, 24–25 не разрешены. [Change](../../changes/application-tools/proposal.md), [границы](../../changes/application-tools/context.md), [API](<../../../Documentation/Technical documentation/19-application-tools.md>).

Приложение предоставляет full-schema validator и авторизацию, scoped handler и выбранные tool names. Registry не выдаёт права. MaxSteps считает модельные шаги с pending calls; MaxCallsPerStep ограничивает fan-out, MaxConcurrency — число scopes. Общий monotonic timeout включает ожидание между шагами, expiry фиксирован. Cooperative handler cancellation не обещает принудительной остановки: все начатые workers/scopes ожидаются, даже если приложение игнорирует cancellation.

Identity = owner/dialog/incarnation/turn/agent + StepId + исходный output index. Repeated call_id допустим, включая call(x), call(x), output(x), output(x); закрытые пары не исполняются, новые pending calls различаются позициями. Handler Fail означает подтверждённый отказ; Timeout/exception после начала — Unknown без output. Ошибка и Dispose failure сохраняются вместе; результаты соседей и подтверждённый output при late cancellation не теряются. Report чувствителен и не предназначен для логов.

Пользователь явно согласовал durable recovery в20. Optional IToolExecutionCheckpoint даёт awaited pre-handler границу без реализации хранения. Этап20 обязан записать начало до действия, сериализовать короткие version-aware записи одного диалога, использовать отдельные scopes/UoW и блокировать uncertain recovery. Null checkpoint/session-memory не защищают restart. Например, full GetOrderStatus output с исходным call_id сохраняется приложением через IDialogTurnWriter; actual ContextBuilder включит его в следующий вопрос того же владельца. Isolated scoped-state тесты не подтверждают real DbContext или атомарность бизнес-БД; на19 persistence/transport не менялись. CLI отсутствует; validation и archive не выполнены.

## Сжатие этапа18

Координатор принял этап18 2026-10-04: core172/0/0 + transport165/0/0, manifest34 и совпадение main/delta проверены. Локальный коммит18 выполнен: 73045a151b6b48accd0fece98f75858c5336a16c. Историческая остановка после18 снята новым поручением, текущая граница19 приведена выше. Передача (история Git). CLI validation остаётся невыполненной, change не архивирован.

Этапы00–18 приняты и закоммичены. Статусы ниже относятся к историческим отчётам этапов. [Change18](../../changes/context-compaction/proposal.md), [принятые решения](../../changes/context-compaction/context.md), [фактический API](<../../../Documentation/Technical documentation/18-context-compaction.md>).

Пользователь выбрал persistable-only compact: active window + следующий contiguous terminal prefix, включая0. Providers, InProgress tail и новый unsaved input остаются отдельно, но входят в полный threshold/budget. Builder вызывается один раз, transient snapshot фиксирован на сценарий. Например, terminal turn1 и InProgress turn2 дают through1; после save полный request содержит providers+новое окно+turn2+new input без дубликатов. Broken known pairs/empty candidate не активируются.

Opaque Completed с null estimate по решению пользователя сохраняется с UnknownBudget, после чего цикл останавливается. Ни UnknownBudget, ни TargetReached/NoReduction/PassLimit/NotRequired не разрешают generation: нужен отдельный full-request guard17. Known non-reduction не принимается. Counter не использует прошлый usage; нового server estimator нет. Fresh UTC перед save, original/read либо successful-save token, без refresh/retry. Ошибка второго прохода оставляет первый успешно сохранённый. История и fixed expiry неизменны; исключение после частичного успеха требует перечитать состояние обычным reader.

Compact transport проверяет response.compact* и output с optional status. Output/envelope canonical, continuation null: compact id не объявлен generation anchor. Вызов actual HttpClientLibrary ограничен CompactTimeout. Проверки изолированы, live upstream/DB на18 не проверялись; CLI validation недоступна и change не архивирован.

## Offline tokenizer этапа17

Этап16 принят/закоммичен085779a15c4126ac567a6d1307f497dcae8dc9c5. Этап17 реализован, адресно проверен и принят координатором; локальный коммит31 утверждённого файла разрешён. Этапы18–25 не начаты, checkpoint18 не достигнут. [Change](../../changes/model-tokenizer/proposal.md), [решение](../../changes/model-tokenizer/context.md), [точный API, pinned источники/дата/hashes и ограничения](<../../../Documentation/Technical documentation/07-tokenizer-and-settings.md#проверенный-exact-mapping-и-источники>). CLI отсутствует, validation не выполнена, changes не архивированы.

Microsoft.ML.Tokenizers2.0.0 с embedded O200kBase/Cl100kBase2.0.0 даёт offline BPE. Direct Bcl.Memory10.0.4 устраняет NU1903 transitive9.0.4. Finite exact mappings из OpenAI tiktoken0.12.0 не являются dynamic catalog: gpt-5/gpt-4.1/gpt-4o/o1/o3/o4-mini→o200k_base, gpt-4/gpt-3.5-turbo→cl100k_base; все другие ID/регистр/suffix Unsupported. Дополнительных обязательных моделей пользователь не задал; координатор подтвердил scope. Resource layout и regex pinned к package nuspec commit; ordinary markers не становятся protocol special tokens. Восстановление header/ranks embedded словарей даёт canonical OpenAI hashes, shared LRU cache защищён lock, рабочее состояние на вызов.

Например, новое сообщение «Привет» не заменяет длинные Instructions/provider/history/schema/results: actual builder→counter проверяет весь подготовленный ModelRequest. KnownTokens — сумма обычных BPE counts payload и schema JSON; framing всей известной структуры только локальная оценка, без обещания upper bound/server/billing count. Reserve отдельно, model/effort/transport controls не input text. Opaque/multimodal/unknown fields/controls и continuation со скрытым upstream state оставляют known текст, estimate=null. ID continuation не tokenized input; прошлый usage не бюджет нового запроса.

Public ContextBudgetGuard принимает prepared request+ModelSettingsSnapshot, повторно проверяет settings/exact selection, использует только InputContextWindow, проверяет estimate<=window-reserve без overflow и возвращает ThresholdReached при estimate>=threshold. Null estimate Unsupported; excess Rejected; равенство допустимо по локальной оценке. Это явный вызов приложения, не встроенный send gate14–15. Например, изображение рядом с известным текстом возвращает KnownTokens текста, но guard отказывает даже при большом резерве. Compact18, выполнение tools19, orchestration20 и settings persistence21 остаются последующим этапам; история/expiry не изменяются.

## SSE Responses этапа 15

Этап15 принят и закоммичен `1d99721c4c4689cb06f9d71be2ba02380cdd0458`. Этап16 принят и закоммичен; актуальный статус17 выше. Этапы18–25 не начаты, checkpoint18 не достигнут. [SSE change](../../changes/responses-sse-adapter/proposal.md), [SSE API](<../../../Documentation/Technical documentation/15-responses-sse-adapter.md>). CLI отсутствует, validation не выполнена, changes не архивированы.

## Композиция этапа 16

ContextBuilder получает прочитанный DialogSnapshot, actual ApplicationCallContext, явное nowUtc и ModelRequest с только ещё не сохранённым input. Приложение выбирает упорядоченную последовательность IContextProvider и управляет её scope/правами. Builder последовательно ожидает каждый вклад, сохраняет его любые исходные canonical роли, затем добавляет Items активного окна, полный хвост после terminal prefix и новый input. Инструкции остаются в отдельном системном поле Instructions; tools/parameters/exact model/effort/явный continuation сохраняются. Нет неявного продолжения из compact/ModelSteps, envelope не становится input, output из ModelSteps не дублирует Items.

Пользователь согласовал отказ до готового запроса при известном function_call без результата, включая partial arguments после обрыва. Проверка call_id идёт по полной последовательности; каждый output закрывает один предшествующий незакрытый call, ID может повторяться в отдельных парах. Скрытые вызовы opaque/unknown state не проверяются, arguments/output не переписываются. При ошибке исходная история и lifecycle отчёты остаются целыми. Пример: call окна + output хвоста допустимы, call хвоста без результата — явный Conflict, без выдуманного output.

Owner/dialog/expiry/prefix проверяются до provider I/O. now==expiry запрещает подготовку, prefix0 сохраняет всю историю, InProgress не покрывается; terminal Incomplete/Failed/Canceled не объявляются успешными, но являются конечными статусами prefix. Нет persisted agent ownership: snapshot не содержит AgentId; actual AgentId передаётся выбранным приложением провайдерам, transport проверяет continuation binding. DTO/token не разрешают позднюю запись, её guards остаются в write UoW, без внешнего I/O.

59 composition cases и 27 затронутых contract cases этапа16 прошли, 0 failed/0 skipped; test project и ядро собраны без предупреждений/ошибок. На16 tokenizer/budget не реализовывались; актуальная реализация17 описана выше. Compact/tools execution/orchestration/поиск отсутствуют. [Change](../../changes/context-composition/proposal.md), [API](<../../../Documentation/Technical documentation/16-context-composition.md>), точные проверки и manifest (история Git). CLI validation не выполнена, change не архивирован.

Существующий callback выбирает SSE stream=true, null сохраняет JSON этапа14. Actual HttpClientLibrary возвращает wrapper; gateway owns его disposal и deadline CTS. SSE framing читает строгий UTF-8 (начальный BOM допустим) независимо от fragment boundaries; multiline data объединяется LF. EOF/DONE не completion. Непустой terminal output авторитетен; empty/absent допускает собранные indexed items. Raw envelope остаётся исходным, backfill не переписывает его. Unknown/opaque item fields сохраняются, tools не выполняются.

Например, function_call added, arguments.delta="{\"id\":" и EOF возвращают Incomplete с call_id/partial arguments. Приложение не принимает это как успешный инструмент. Caller после данных возвращает Canceled; deadline после данных — Failed/Timeout с тем же output. Callback exceptions распространяются тем же объектом, обновления sequential awaited без background tasks. JSON и SSE имеют тот же bound continuation, без нового account policy. Binding — trusted-data guard, не доказательство upstream account ownership.

Изолированный transport suite191/0/0, адресный cleanup regression7/0/0; actual library/fake handlers/local streams без сети/hosting. Live compatibility не доказана, DB/core suites не повторялись при неизменном ядре. Stable context подробнее в техничке; historical этап14 ниже сохранён с явным checkpoint.

## JSON Responses этапа 14 (исторический checkpoint)

Статус: **Реализован, адресно проверен и принят координатором; локальный коммит разрешён**. Пользователь возобновил работу после исторической паузы после 13; только этап 14. Этапы 15–25 не начаты, checkpoint18 не достигнут. [Change](../../changes/responses-json-adapter/proposal.md), [фактический API/пример](<../../../Documentation/Technical documentation/14-responses-json-adapter.md>), команды/результаты/manifest (история Git). CLI validation не выполнена; limitation принята координатором, change не архивирован.

Public AddCodexLbResponses регистрирует JSON IModelGateway вместе с существующим catalog/resolver и actual HttpApiClient. App owns HttpClient/logging/handlers; adapter owns deadline/linked CTS. Только fake HTTP/local streams проверены, live upstream не доказан. Никаких network retries либо key/model/account fallback.

Пример: input содержит function_call_output и encrypted reasoning; completed output состоит только из function_call/opaque compaction. Items/order/unknown fields сохраняются, usage/model/error и весь envelope отдельны от next input. ModelRequestParameters хранит независимые дополнительные контроли; обязательные поля не override. Include по умолчанию запрашивает encrypted reasoning, explicit include сохраняется. На checkpoint14 SSE callback/CompactAsync были Unsupported; SSE реализован этапом15 выше, CompactAsync остаётся Unsupported.

Согласован 2026-10-04 binding продолжения к dialog/owner/agent/endpoint/key hash без сохранения ключа. Это защита от случайного смешивания trusted app data, не серверная авторизация. Передаются только previous_response_id/x-codex-turn-state; unknown metadata сохраняются. Отсутствующий новый id удаляет старый anchor. Полный malformed id остаётся в envelope, пригодного anchor при этом нет. Upstream owner проверяет codex-lb.

GenerationTimeout действует на send/body; после полного отчёта late caller cancellation сохраняет данные в Canceled, до отчёта — OCE с исходным token. Explicit typed failure приоритетнее late cancellation, caller приоритетнее deadline. Safe error adapter хранит numeric status и closed allowlist type/code/param; raw message/headers/body/reason/exception никогда не логируются. Canonical envelope чувствителен и сохраняет исходную модельную ошибку для протокола.

## Каталог моделей и ключи этапа 13

Статус: **Реализован и принят; запрещённые проверки пропущены**. Исторический checkpoint приёмки 2026-10-03: цепочка приостановлена после 13, этапы 14–25 не начаты на тот момент. Текущий этап 14 описан выше. [Change](../../changes/model-catalog-and-keys/proposal.md), [фактический API](<../../../Documentation/Technical documentation/13-model-catalog-and-keys.md>), команды и ограничения (история Git). CLI validation не выполнена; change не архивирован.

IIndividualModelKeySource принадлежит приложению. CodexLbModelAccessResolver использует SharedApiKey только при null; заданный ошибочный ключ, exception источника или отказ сервера не разрешают fallback. ModelAccess передаётся на вызов и не входит в persistence/безопасные snapshots. Приложение владеет HttpClient и своими logging scopes/handlers; AddCodexLbModelCatalog создаёт actual HttpApiClient текущей HttpClientLibrary без регистрации host или сетевых побочных действий.

Текущий local codex-lb возвращает OpenAI-compatible каталог без client_version, с metadata.input_context_window. `_resolved_context_window` трактует его как доступный input budget; output повторно не вычитается. Например, threshold=32000+reserve=4096 проходит при 36096 и отклоняется при 36095. Нет metadata/input budget — явный Unsupported без подстановки ContextWindow. Новый каталог проверяет новые усилия/бюджет; старые snapshots независимы. Флаги не доказывают Responses/compact, серверная auth policy принадлежит codex-lb.

Reader только читает/проверяет model/effort/threshold/reserve, не сохраняет выбор, не токенизирует и не исполняет turn. Полное управление settings/status остаётся этапу 21. Ошибки HTTP маппятся только по статусу, JSON/shape отклоняется фиксированным Rejected; raw details/preview/headers/exception message не публикуются. Error capture 64 КиБ и completeness остаются в HttpClientLibrary, preview не трактуется как envelope. Уже полученный typed failure сохраняет тот же ServiceError перед проверкой поздней отмены; успешный ответ после cancellation не разрешает snapshot. Подставные handlers/локальные streams проверяют pipeline без сети и не доказывают upstream или серверную авторизацию.

## Сценарное сохранение этапа 10

Этап 10 реализован и принят; запрещённые проверки пропущены. Существующие Application write ports реализованы четырьмя узкими UoW в EF-адаптере. Общий scope использует текущую EFCoreLibrary session, Serializable transaction, root concurrency values и cleanup; read ports отдельны. Локальный gate отклоняет concurrent/nested operations одного DI scope. Внешние модель/инструмент не исполняются в transaction.

Domain Restore валидирует сохранённые timestamps/revision/turns/все contexts без replay; private lifetime остаётся локальным экземпляру. Например, ответ модели сохраняется с исходным DialogWriteToken после внешнего ожидания. Новая incarnation либо revision отклоняет старый результат, даже если публичный ID прежний. Context prefix не удаляет items/отчёты; UTF-8 размер включает фактически сохраняемые payload-колонки.

Begin/commit/cleanup uncertainty блокирует scope; неизвестные исключения и provider serialization failures не становятся ожидаемым Conflict. Только доказанный root concurrency failure на save и точный primary-key collision создания имеют ожидаемую классификацию. Автоматического retry нет. Соседние библиотеки не менялись; migrations/startup/Responses/cleanup orchestration остаются будущими этапами.

Проверки: 107 core и 108 persistence tests, плюс адресное усиление actual UpdateItemRepository/tracker проверки (1/1); без БД, SQL, network и hosting. Fakes не доказывают relational atomicity. OpenSpec CLI недоступен; change не архивирован. [API, пример и ограничения](<../../../Documentation/Technical documentation/10-scenario-unit-of-work.md>), полный отчёт (история Git).

## Явное обслуживание этапа 12

Этап 12: **Реализован и принят; запрещённые проверки пропущены**. AddAgentBridgeDatabaseMaintenance подключает scoped `IDatabaseMaintenance<AgentBridgeContextKey>` общего EFCoreLibrary coordinator, выбирает только SQLite/PostgreSQL по DatabaseOptions и сохраняет общий root gate. Вторая orchestration, host и автоматический вызов не добавлены. Domain/Application, generated миграции и соседние библиотеки не изменены.

Пример: приложение останавливает writes/DDL/другие экземпляры, создаёт отдельный scope и явно вызывает UpdateExistingAsync для существующей БД. Без pending результат Unchanged не содержит backup. Первая установка выбирается отдельно через InitializeNewAsync и не является fallback после ошибки пароля. Итоговая стадия/Code доступны через ILogger приложения; результаты/ошибки/отмена остаются библиотечными. Неизвестный исход poisons общий gate, новый scope не снимает запрет.

DatabaseBackupOptions требуют абсолютный каталог и явный положительный BackupRetentionPeriod без default. PostgreSQL также требует абсолютный pg_dump path, major 10+ и конечный cleanup timeout. Конкретное число дней выбирает приложение до рабочего использования; retention не исполняется библиотекой и не совпадает с expiry диалогов. Provider owns format/scope/private workspace/no-overwrite; receipt не доказывает восстановимость.

164 persistence tests прошли (50 новых), 0 failed/skipped; финальные builds 0 warnings/errors. Fakes доказывают coordinator order/failures/cancellation/collision/gate, registration/metadata не открывают connection. БД/SQL/backup/restore/native/process/hosting пропущены по указанию пользователя; OpenSpec CLI validation не выполнена и change не архивирован. [Реальный API](<../../../Documentation/Technical documentation/06-database-maintenance.md#подключение-agentbridge-этапа-12>), отчёт этапа (история Git).

## Назначение

AgentBridge позволяет подключить ИИ-агента к приложению на C# и .NET 10 и повторно использовать общую логику диалогов, контекста и инструментов в ASP.NET Core, WPF, Telegram-ботах и других SDK-style приложениях. Имя проекта и репозитория — `agent-bridge`.

AgentBridge — название разрабатываемой библиотеки. Нормативные требования находятся в [spec.md](spec.md).

Подробное описание поддерживается по разделам в [Documentation](../../../Documentation/README.md): [Business logic](<../../../Documentation/Business logic/README.md>) и [Technical documentation](<../../../Documentation/Technical documentation/README.md>).

## Согласованные границы

Библиотека распространяется обычными DLL. Подключающее приложение выбирает SQLite или PostgreSQL, задаёт подключение, мягкий порог байтов на диалог, срок хранения от создания и порог сжатия в токенах в собственной конфигурации. Начальные значения: 10 МиБ содержимого, 7 дней, 32 000 токенов. Поиск по старой истории не входит в текущий объём.

Ядро агента отделено от интеграций. Адаптер codex-lb использует HttpClientLibrary. Доступ к данным построен на EFCoreLibrary с приоритетом базовых операций чтения, создания, изменения и удаления. Спорные моменты развивающихся библиотек обсуждаются с пользователем до выбора решения.

Приложение может читать безопасные настройки, менять модель/effort и показывать `ExpiresAtUtc`. Индивидуальный ключ пользователя имеет приоритет, общий применяется при его отсутствии. Логирование проходит через Serilog приложения.

## Реализованная основа диагностики

Этап 03 предоставляет `AddAgentBridgeDiagnostics` и `AgentBridgeDiagnostics` через стандартный `ILogger<AgentBridgeDiagnostics>`. Это наблюдение, не AgentRunner и не отдельный logging framework: provider, Serilog logger, sinks, фильтры, enrichers и освобождение ресурсов выбирает приложение. В production нет зависимости от Serilog и обращения к `Log.Logger`. Связь с настоящим Serilog provider проверена изолированно с sink в памяти; автоматическая диагностика будущих HTTP/storage-сценариев ещё не подключена.

Имена операции берутся из закрытого enum; корреляция — непустой GUID. Каждое наблюдение получает отдельный OperationId и монотонно измеренную DurationMs. `Complete`/`Fail` дают единственное итоговое событие с Operation, OperationId, CorrelationId, Status, ErrorCode и DurationMs. Наличие в enum имён будущих операций не означает их реализации. Отсутствие явного завершения не выдаётся за успех.

`Fail` не передаёт исключение logger, не читает Message/ToString/Data/InnerException и не принимает URL, configuration objects или текст диалога. Отказ от произвольного payload предотвращает утечки через форматирование исключений; диагностический код ошибки выбирается из фиксированного набора. Приложение отвечает за свои ambient scopes/enrichers и журналы других компонентов. На этапе 03 HttpClientLibrary не изменялась; её последующее согласованное развитие описано ниже.

Для OperationCanceledException передаются два раздельных исходных токена: caller и локальный deadline, без linked token. Caller имеет приоритет, если сработали оба: Canceled/Information; только deadline — DeadlineExceeded/Warning; отсутствие подтверждённого источника — Failed/Error с UnattributedCancellation. Обычная ошибка, включая TimeoutException, не меняет причину только по имени типа или состоянию токенов. Наблюдение не отменяет работу и не заменяет выброшенное исключение. Владелец сценария сам повторно выбрасывает исходную ошибку.

Пример доступной операции: приложение начинает `ConfigurationValidation`, явно вызывает существующий `IStartupValidator.Validate()`, затем `Complete`; в catch вызывает `Fail(error)` и `throw`. Пример кода и контракт: [техническая документация](../../../Documentation/Technical%20documentation/07-tokenizer-and-settings.md#serilog), результаты 36 тестов ядра (18 новых): этап 03 (история Git). Нормативный [spec.md](spec.md) не меняется: реализуется ранее согласованная диагностика, без новых бизнес-сценариев.

## Прочие согласованные границы

На этапе 04 пользователь разрешил изменения HttpClientLibrary: default-safe логирование, статусный Message, None/opt-in JsonStructure и отдельно ограниченный транспортный error contract. Выполнены проверки библиотеки на net8/net10; адаптер AgentBridge ещё не подключён. Подробности API и результаты: [HTTP-контракт](<../../../Documentation/Technical documentation/03-http-and-codex-lb.md>) и этап 04 (история Git).

Структурная сводка намеренно не содержит текст body, исходные имена и значения. Это позволяет исключать секретные значения без обещания универсального распознавания секретов в произвольном тексте. Например, `{"private_key":"secret","items":[1]}` даёт только виды узлов и числовые счётчики. Объём и структура остаются наблюдаемыми метаданными. Режим текста и app-owned sanitizer не входят в принятый объём.

Для будущих этапов 13–15 ошибка сохраняет raw headers и body до 65536 байтов по умолчанию с явной полнотой. Полный транспортный текст может оказаться невалидным JSON; prefix Truncated нельзя выдавать за complete envelope. Строгий UTF-8 предотвращает скрытую замену неверных байтов, но иные объявленные кодировки дают UnsupportedContent. Byte limit проверяется дополнительным байтом, поэтому чтение ошибки может длиться дольше прежнего 2000-char snippet; cancellation остаётся ответственностью вызывающего кода. API сохраняет старые конструкторы, но содержимое Message и формат логов меняются.

ErrorResponse и прежние свойства исключения могут содержать секреты: библиотека их не логирует, а приложение отвечает за свои enrichers, scopes и обработку результатов. Type/code/param, server correlation и retry-семантика остаются будущему адаптеру; отсутствие полного envelope не разрешает повтор.

Порядок check/backup/migrate взят как функциональный образец из AquaByte-Ledger. Этап 05 реализован и принят; запрещённые проверки пропущены. В EFCoreLibrary реализован общий coordinator и четыре optional maintenance-модуля SQLite/PostgreSQL/SQL Server/MySQL; commit `a1747388ab0eb2be6da3031535fd88e7533b8df1`. AgentBridge сохраняет только SQLite/PostgreSQL в options; подключение EF adapter и startup остаётся последующим этапам. Очистка истёкших диалогов использует базовые репозитории, расписанием вызовов владеет приложение.

Выбран явный SingleInitializer: приложение останавливает другие экземпляры, writes и DDL. Это позволяет не выдавать локальный SemaphoreSlim за distributed lock. EF connection удерживается между проверками, но приложению нужен стабильный прямой endpoint без failover/proxy routing и автоматических reconnect. Пример: приложение с существующей PostgreSQL БД явно вызывает `UpdateExistingAsync`; только при pending migrations выполняются pg_dump, подтверждение receipt и повторная сверка цели перед migration. `InitializeNewAsync` выбирается отдельно и никогда не служит fallback после ошибки пароля.

Scope ограничен реальным механизмом: SQLite — native backup обычной main без attachments; PostgreSQL — custom dump выбранной БД без global roles; SQL Server — full COPY_ONLY/CHECKSUM на сервере с HEADERONLY/VERIFYONLY, без server logins/внешних ключей; MySQL — InnoDB database/routines/triggers/events без accounts, tablespaces и replication topology. MySQL требует доступного и выключенного partial_revokes и прямых global grants для доказательства полноты metadata. Технический driver — MIT MySqlConnector; совместимый EF provider выбирает приложение, mandatory Oracle dependency нет.

Завершённые backup сохраняются до явной политики оператора; удаление диалога не стирает данные из старых копий. Credentials private и временные, но не удаляются, пока неизвестно, остановился ли использующий их процесс. CleanupUnconfirmed отравляет gate, singleton сохраняет ownership до explicit RetryCleanupAsync; recovery файлов/процесса не доказывает целостность схемы и не снимает gate. SQL Server после dispatch требует отдельной операторской проверки остановки. Restore не автоматизирован и не проверен реальным восстановлением. Конечные budgets кооперативны, без гарантии немедленного прерывания зависшего native/OS вызова.

Результаты адресной сборки, изолированных тестов и платформенные ограничения находятся в этапе 05 (история Git); API и эксплуатационные предпосылки — в [техническом описании](<../../../Documentation/Technical documentation/06-database-maintenance.md>) и README EFCoreLibrary. Реальные БД, SQL, backup/restore и процессы в этих проверках не запускались.

Приложение владеет бизнес-данными, авторизацией и обработчиками инструментов. AgentBridge собирает контекст и координирует обращение к модели. codex-lb сохраняет свою роль upstream-шлюза: выбор аккаунта, маршрутизация и передача ответа.

## Прикладные контракты этапа 07

Этап 07 определяет независимые прикладные порты и принят; запрещённые проверки пропущены. [Описание API](<../../../Documentation/Technical documentation/09-application-ports.md>) отделяет канонические items от полного envelope, результатов шагов и continuation. Контейнеры используют независимый JsonElement.Clone без реализации JSON/SSE mapping. ModelAccess фиксирует уже выбранный ключ на вызов; выбор ключа реализован этапом 13. Например, output reasoning содержит encrypted_content, а envelope того же шага — id/usage/unknown metadata; оба снимка сохраняются отдельно, envelope не отправляется как input item.

Storage ports выражают короткие атомарные операции, а не готовую persistence. Incarnation/revision получаются от хранилища, не из private lifetime Domain-объекта. После ожидания модели старое условие записи нельзя заменять свежим ради обхода конфликта. Пример отказа: ID и revision совпали после пересоздания, но incarnation другой — старый ответ не записывается. Этап 08 добавляет EF-модели/DI; CRUD/UoW и восстановление реализованы этапами 09–10; реальная concurrency на БД не проверялась. Contract fakes доказывают только заменяемость и форму условий. Точная граница Responses items также остаётся последующим этапам. Проверены 93 теста ядра, включая 27 новых; запрещённые интеграции пропущены.

## Формат хранения этапа 08

Статус: **реализован и принят; запрещённые проверки пропущены**. Изменение [persistence-models](../../changes/persistence-models/proposal.md) остаётся неархивированным. Общий AgentBridgeDbContext использует локальный EFCoreLibrary, Microsoft EF/Relational/SQLite 10.0.11 и Npgsql provider 10.0.3. На этапе 08 Domain не менялся: DTO отделены от агрегата. Валидирующая rehydration добавлена этапом 10.

Таблицы разделяют диалог, обращения, полные канонические items, результаты model steps и принятые compact. Turn ID локален диалогу, step ID — обращению; composite FK сохраняет родительское владение. Порядок задан Sequence/Version, не временем/порядком выдачи provider. Активный compact — максимальная принятая Version, старые состояния и история сохраняются. ThroughTurnSequence не фильтрует будущие outputs/tool-results.

Например, function_call_output с call_id хранится полным item; envelope того же model step с id/usage/unknown metadata сохраняется отдельно, как и opaque continuation. ModelResponseRecord сохраняет весь lifecycle/output, включая Failed/Incomplete/Canceled; compact имеет Completed constraint. FormatVersion=1, повреждённые или несовместимые данные отклоняются явно. ModelAccess/API keys не входят в persistence DTO, payload не логируется.

UTC ticks в INTEGER/bigint сохраняют точность и сортировку expiry на обоих providers. JSON text избегает provider-нормализации. OwnerId остаётся без нормализации и искусственного MaxLength; отдельного owner-индекса нет, поскольку текущие порты читают по ID. Индексы поддерживают порядок и ограниченную очистку ExpiresAtUtc/Id. Fixed-field и concurrency metadata не доказывают существование/owner/expiry/accessID/incarnation/revision guards; их атомарная реализация — сценарные UoW этапа 10, вне ожидания сети.

Явный AddAgentBridgePersistence после AddDatabaseConfiguration регистрирует один scoped adapter/context-key и base repositories. Default SQLite и автоматическое обслуживание отсутствуют; sensitive data logging выключен. Проверены 34 persistence-теста (25 новых), две сборки без warnings/errors. Metadata/serialization/DI не доказывают relational enforcement или restart на БД. БД/SQL/migrations/backup/hosting/процессы пропущены по указанию пользователя; OpenSpec CLI отсутствует в PATH. [Фактический API](<../../../Documentation/Technical documentation/02-efcorelibrary.md#реализация-этапа-08>), команды и ограничения (история Git).

## Адаптеры базовых репозиториев этапа 09

Реализован и принят; запрещённые проверки пропущены. Base predicate/include API текущей EFCoreLibrary выражает parent filters и сортировку до take; custom query и прямой EF CRUD не нужны. `RecordStaging<TEntity>` делегирует одиночные/пакетные create/update/delete без сохранения и без Application success. Узкие query adapters и scoped read ports подключаются через `AddAgentBridgePersistence`; новые Application repository ports не вводились, saving/atomic writes/rehydration остаются этапу 10.

`DialogReader` сохраняет всю историю и отдельные полные отчёты, активен максимальный Version compact. Например, ThroughTurnSequence=1 не удаляет tool result первого turn. Primitive owner/incarnation/revision фиксируются до детей и проверяются повторным base read после них; delete/recreate того же ID не позволяет отдать чужую историю старому владельцу. При смене root возвращается отказ без snapshot/retry. Orphan children и повреждённые формы отклоняются явно. Это не транзакционный снимок. `ExpiredDialogReader` возвращает ограниченные кандидаты expiry <= now в порядке expiry/ID; удаление не реализовано.

71 изолированный persistence-тест (37 новых), builds 0 warnings/errors; base fakes не доказывают provider translation/atomicity/restart. БД/SQL/migrations/hosting/внешние процессы пропущены по указанию пользователя; OpenSpec CLI отсутствует в PATH, validation не выполнена, change не архивирован. [API](<../../../Documentation/Technical documentation/02-efcorelibrary.md#адаптеры-этапа-09>), команды и файлы (история Git).

## Поток одного обращения

Этап 11 реализован и принят; запрещённые проверки пропущены. Отдельные AgentBridge.Persistence.Migrations.Sqlite/PostgreSql assemblies содержат factories общего контекста и сгенерированные InitialAgentBridgeSchema/designer/snapshot. Runtime/factories выбирают одинаковые assembly identities и отдельную служебную историю __AgentBridgeMigrationsHistory через AgentBridgeMigrationsHistory.TABLE_NAME; история EF не входит в пять mapped таблиц диалога. Например, SQLite сохраняет BINARY/INTEGER ticks, PostgreSQL — C/bigint ticks; snapshots соответствуют текущей relational model без SQL/Up/Down исполнения. Пользователь разрешил обе команды pinned dotnet-ef 10.0.11 с --no-build, выполнены SQLite → PostgreSQL однократно; namespace-based snapshot paths оставлены как создал tooling. После генерации 114 persistence tests (6 новых за этап), после history isolation — 6 адресных tests; обе серии 0 failed/0 skipped, builds 0 warnings/errors. Generated шесть файлов не изменены при history isolation. Реальное relational enforcement/restart не проверено; CLI validation не выполнена, change не архивирован. Этап, точные commands и все 33 файла (история Git), [фактический API](<../../../Documentation/Technical documentation/11-provider-migrations.md>).

1. Приложение передаёт сообщение и идентификаторы пользователя и диалога.
2. AgentBridge загружает доступную историю и состояние контекста из настроенной БД.
3. Зарегистрированные источники приложения предоставляют необходимый бизнес-контекст.
4. AgentBridge отправляет запрос через отдельный адаптер в codex-lb.
5. При запросе инструмента AgentBridge обращается к разрешённому обработчику приложения и передаёт результат модели.
6. AgentBridge сохраняет результат обращения и состояние диалога, затем возвращает ответ приложению.

## История и рабочее окно контекста

На этапе 02 реализован конфигурационный API: options ядра и адаптеров, групповые DI-расширения и локальная валидация. Пример: `DialogRetentionOptions.CalculateExpiresAtUtc(createdAtUtc)` при `RetentionPeriod = TimeSpan.FromDays(14)` возвращает дату создания плюс 14 дней. Этап 06 уже фиксирует вычисленные даты в доменном `Dialog`; сохранение в БД ещё не реализовано. Binding использует источник приложения, а сценарии будут получать конкретные options, без `IConfiguration`.

Отсутствующие адрес, модель, выбранный провайдер и строка подключения дают явные ошибки. Локальная проверка лимитов не заменяет проверку каталога и бюджета модели; effort остаётся строкой wire-контракта, дефолт `medium` не гарантирует поддержку. Ключи и подключение находятся во входных options приложения, которые нельзя использовать как безопасный UI-снимок или логировать. Этап 13 реализует выбор ключа и безопасное чтение модельных настроек; полное управление settings/status остаётся этапу 21. Подробности фактического API: [конфигурация](../../../Documentation/Technical%20documentation/05-configuration-and-lifecycle.md).

История в БД нужна для продолжения диалога между запусками и управления сроком хранения. Рабочее окно — часть состояния, передаваемая модели на очередном шаге. Разделение этих обязанностей позволяет уменьшать рабочий контекст без немедленного удаления полной истории.

Сжатие не заменяет ограничения объёма и времени хранения БД. Эти ограничения учитывают также сохранённые результаты сжатия.

## Пример

Этап 06 реализован и принят, запрещённые проверки пропущены: чистый `Domain/Dialogs`, неизменяемые идентичности/дочерние состояния, read-only коллекции, порядок начала обращений, конечные статусы и версии контекста. На `nowUtc >= ExpiresAtUtc` домен отклоняет продолжение и поздние результаты. Настроенные 36 часов сохраняются после активности/compact/изменения options; новый диалог получает новую политику. Доменное удаление очищает дочерние состояния и инвалидирует снимки.

Пользователь согласовал покрытие контекста только префиксом terminal turns, включая 0; выполняющийся turn или дыра в префиксе не считаются покрытыми. Это предотвращает признание будущих outputs/tools уже покрытыми на уровне обращений. Канонический cutoff элементов Responses, payload и composition/compact остаются этапам 14–18; метаданные не заменяют эту реализацию.

Снимок `DialogStateVersion` содержит private случайную идентичность текущей жизни объекта и Revision. Поэтому он отклоняется другим заново созданным объектом даже с тем же ID/Revision. Этап 10 добавляет валидирующий Restore и write ports с проверкой сохраняемого incarnation/revision; реальный restart/relational concurrency не проверены. Получение нового token не разрешает применить результат, построенный по старому контексту. В памяти агрегат не потокобезопасен и не выбирает очередь конкурентных обращений.

Проверки этапа 06: 66 passed / 0 failed / 0 skipped, включая 30 новых доменных; затронутые ядро/тестовый проект собраны без ошибок и предупреждений. Приложения, БД и реальные HTTP не запускались. [Фактический API и пример](<../../../Documentation/Technical documentation/08-dialog-domain-state.md>), команды и пропуски (история Git).

Пользователь Telegram-бота спрашивает: «Что с моим заказом?». Агент запрашивает инструмент `GetOrderStatus`. Обработчик приложения проверяет доступ пользователя к заказу и получает сведения через бизнес-сервис. AgentBridge передаёт результат модели и сохраняет ответ в диалог.

При следующем сообщении «Когда доставят?» AgentBridge восстанавливает контекст этого диалога. Пользователю не требуется заново указывать заказ, если необходимые сведения остаются доступны в рамках политики хранения.

## Настройки и статус конкретного диалога — этап21

Пользователь выбрал хранение model/effort в БД AgentBridge для конкретного диалога и независимую settings version. Defaults остаются у приложения. Например, активный ход начинает high, UI сохраняет low, этот ход завершает high, следующий начинает low; request override применяется только к одному ходу. DialogSettings не меняет revision/даты истории. Token и SelectionVersion доступны в safe read snapshot для следующего CAS; stale save даёт Conflict без повтора. Driver busy/serialization и неизвестный commit не маскируются ожидаемым конфликтом.

Пользователь подтвердил отдельный compatibility порт приложения: opaque другой/неизвестной selected модели без подтверждения даёт Unsupported с сохранением контекста. Selected/server model передаются раздельно, совпадение server имени не доказывает совместимость. Model-independent inspector отличает shape от доступности BPE mapping. Standalone compact и historical строки имеют nullable provenance и не получают выдуманное имя.

Safe status сохраняет сроки и байты даже после expiry или отказа каталога. Размер относится к сохранённому рабочему input; transient providers/new input/tools следующего run проверяются отдельно. Null full estimate не заменяется known tokens, CanContinue не гарантирует full generation budget. Settings, pinned snapshots и provenance не входят в ContentBytes содержимого. Down/Up21 сохраняет canonical историю и count, но теряет новые metadata; Up возвращает null.

Схема21 создана штатным tooling по отдельному разрешению; actual SQLite/PostgreSQL checks подтверждают restart/CAS/races/rollback/running snapshot и Down/Up. HTTP проверен только actual HttpClientLibrary/fake handler. OpenSpec CLI отсутствует, static review не называется validation, change не архивирован. [Нормативные требования](spec.md), [API и ограничения21](<../../../Documentation/Technical documentation/21-settings-and-dialog-status.md>), команды, manifest и результаты (история Git).

## Очистка диалогов — этап22

`AddAgentBridgeDialogCleanup` регистрирует scoped `ExpiredDialogCleanup` без I/O; приложение явно вызывает `CleanupAsync(limit, cancellationToken)`. Один пакет, один read scope, sequential отдельные deletion scopes и fresh UTC. `Completed` означает только обработанный snapshot, не опустошение очереди. Нет scheduler/drain-loop/retry, новых options или зависимости от SoftContentLimitBytes.

Индивидуальные Deleted/Failed/Unknown/NotAttempted сохраняются в immutable отчёте. Expected refusal даёт Partial и не мешает соседям. Caller cancellation возвращает Canceled; неожиданные exceptions, включая отдельную OCE из DisposeAsync, распространяются, LastResult сохраняет Interrupted и уже принятые исходы. Aggregate primary+cleanup сохраняется. Unknown не подтверждает commit/rollback, success порта сохраняется до освобождения scope.

Actual SQLite/PostgreSQL проверки22 подтвердили equality/cascade шести таблиц включая settings, partial SQL rollback второго delete, stale/recreate candidates и поздние response/compact/settings active runner. Stale revision — управляемый interleaving с историческим pre-expiry временем, не разрешение late write. Изолированные scopes/doubles не заменяют relational evidence. Подробности: [API22](../../../Documentation/Technical%20documentation/22-expired-dialog-cleanup.md), отчёт22 (история Git).

