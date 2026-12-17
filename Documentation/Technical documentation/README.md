# Техническая документация AgentBridge

Документы описывают фактические API ядра, хранения, транспорта, AgentRunner20, settings/status21, очистки22 и поставку24. Вход для потребителя — [руководство25](25-usage-guide.md) с бинарно проверенными C# примерами. Реализация00–25 завершена в документированных границах; этап25 принят координатором; full hash итоговой локальной фиксации сообщается отдельно. Проверки и ограничения находятся в карте evidence (история Git).

| Раздел | Содержание |
| --- | --- |
| [Bounded history B03](31-bounded-history.md) | Явная PostgreSQL/SQL Server operation policy, scalar preflight/payload bounds, strict reader/runner, safe overflow и границы проверки |
| [Локальное чтение файлов](32-file-inspection.md) | AgentBridge.Files, форматы, ограничения и выдача фрагментов |
| [Каталог диалогов и durable recovery](30-dialog-catalog-and-recovery.md) | Actual bounded metadata/feed API, epoch-aware runner writes, append-only effective context, trusted evidence и отдельная приёмка Ledger |
| [Архитектура](01-architecture.md) | Фактические проекты, направления ссылок, DLL и обязанности существующих типов и контрактов |
| [EFCoreLibrary](02-efcorelibrary.md) | Актуальный API, persistence DTO, scoped DI, base read/staging adapters и границы непроверенной БД |
| [HTTP и codex-lb](03-http-and-codex-lb.md) | HttpClientLibrary, Responses, compact, ошибки и сохранение протокольного состояния |
| [Переиспользование бота](04-telegram-relay-reuse.md) | Что пригодно из TelegramCodexRelayBot и что требует переработки |
| [Конфигурация и жизненный цикл](05-configuration-and-lifecycle.md) | Options, scoped-сессии, согласование удаления и проверка |
| [Обслуживание БД](06-database-maintenance.md) | Явный maintenance API AgentBridge, backup options, стадии/ошибки/отмена и ограничения EFCoreLibrary |
| [Tokenizer и настройки](07-tokenizer-and-settings.md) | Подсчёт токенов, выбор ключа, безопасные настройки и фактическая диагностика/Serilog приложения |
| [Доменное состояние диалога](08-dialog-domain-state.md) | Фактический агрегат, владение, фиксированный срок, статусы, версии и границы cutoff/concurrency |
| [Прикладные контракты](09-application-ports.md) | Независимые порты, результаты lifecycle, канонические снимки и короткие сценарии хранения |
| [Сценарные Unit of Work](10-scenario-unit-of-work.md) | Write ports, общий scope EFCoreLibrary, Domain Restore, guards и ограничения атомарности |
| [Provider migrations](11-provider-migrations.md) | Отдельные сборки/factories, runtime identity, tooling, подготовленная модель и блокер генерации |
| [PostgreSQL](12-postgresql-provider.md) | PostgreSQL provider, text/C mapping, migrations/maintenance и ограничения проверки |
| [SQL Server](12-sql-server-provider.md) | Явный MSSQL, binary owner, migrations/maintenance и границы проверки |
| [Каталог моделей и ключи](13-model-catalog-and-keys.md) | Application source, per-call доступ, dynamic capabilities, проверка model/effort/input budget и безопасные снимки |
| [JSON Responses](14-responses-json-adapter.md) | Public DI/gateway, canonical controls/items/envelope, bound continuation, safe errors, deadline/caller/disposal |
| [SSE Responses](15-responses-sse-adapter.md) | Fragmented/multiline framing, partial/terminal canonical state, callback ownership, cancellation/disposal и изолированные проверки |
| [Композиция контекста](16-context-composition.md) | Public ContextBuilder, ordered providers/window/tail/new input, роли/known function pairs, snapshot guards, отмена и ограничения |
| [Сжатие контекста](18-context-compaction.md) | Compact JSON, terminal prefix/transient граница, atomic save, bounded passes, UnknownBudget и отдельный guard генерации |
| [Инструменты приложения](19-application-tools.md) | Registry/обязательный validator/scoped handler, step/output identity, bounds, canonical результаты, partial failures и граница durable recovery20 |
| [Полный ход агента](20-agent-turn-orchestration.md) | Fixed settings/access/providers, compact/guard/model/tools, short scopes, durable journal, partial/cancel/restart и ограничения |
| [Настройки и статус диалога](21-settings-and-dialog-status.md) | Safe read/select/status, per-dialog independent version, atomic run snapshot, expiry/bytes/context и opaque compatibility |
| [Очистка истёкших диалогов](22-expired-dialog-cleanup.md) | Явный bounded пакет, отдельные scopes/fresh UTC, partial/canceled/unknown и existing guards/cascade |
| [Поставка DLL](24-dll-delivery.md) | .NET10/win-x64, полный состав PostgreSQL, XML/inheritdoc, бинарные ссылки и внешние требования |
| [Подключение и использование](25-usage-guide.md) | Проверяемые C# примеры DI/config/dialog/tools, ключи/модели, status/expiry/cleanup и обязанности приложения |
| [Стандартная регистрация](26-integration-registration.md) | Выбор bundle, default codex-lb, Sub2Api generation без compact, локальное происхождение и новый формат истории, required logger/source/factory и lifetimes/overrides без I/O |
| [Usage, files и images](27-auxiliary-model-operations.md) | Optional gateway, deadlines, snapshots и явный ServerValidation/ручной force compact |
| [Модули провайдеров и общая поставка](28-provider-modules-and-shared-delivery.md) | Явный PostgreSQL/SQL Server, независимый общий EF-адаптер и DLL dedup по SHA256 |
| [Собственные DLL и NuGet](29-dll-and-nuget-delivery.md) | Обязательные PackageReference, exact версии, locks и компактная поставка для приложения |

Связанные документы: [бизнес-логика](<../Business logic/README.md>), [OpenSpec agent-runtime](../../openspec/specs/agent-runtime/spec.md).
