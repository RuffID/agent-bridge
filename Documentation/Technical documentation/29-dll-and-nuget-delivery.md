# Собственные DLL и обязательные NuGet-зависимости

## Внешние входы сборки AgentBridge

Адаптеры подключают EFCoreLibrary, её maintenance-модули и HttpClientLibrary через DLL из `libs/EFCoreLibrary` и `libs/HttpClientLibrary` внутри репозитория. Внешние проекты и их `obj` не требуются ни Visual Studio, ни CLI. Внутренние ссылки между проектами AgentBridge сохраняются. Прямые NuGet requirements бинарных библиотек заданы в импортируемых `.props`; проекты, использующие внешние типы, импортируют те же бинарные ссылки явно.

В `provenance.json` каждой библиотеки сохранены исходный Release net10.0 комплект, хеш его manifest, версия исходников и SHA256/размер скопированных DLL/XML. При обновлении нужно сверить весь совместимый набор файлов и package requirements. Базовая EFCoreLibrary не имеет XML в исходной поставке.

Prepare-DeliveryTests использует эти локальные бинарные входы в fingerprint. Поля `efRevision`/`httpRevision` нового комплекта получают префикс `binary-input-sha256-`; они описывают бинарные входы, а исходное происхождение остаётся в `libs`. Требования и причина перехода: [OpenSpec change](../../openspec/changes/use-external-library-dlls/specs/agent-runtime/spec.md), [контекст](../../openspec/changes/use-external-library-dlls/context.md).

После перехода на локальные DLL штатная подготовка успешно пересобрала шесть Release-вариантов PostgreSQL/SQL Server для win-x64/linux-x64/linux-arm64, два DLL/NuGet и два shared-комплекта в `artifacts/delivery-tests/current`. Хеши внешних DLL совпали с входными библиотеками; каждый граф содержит бинарные `reference`, без внешних проектов. PostgreSQL bundle сохраняет 12 прямых package roots, SQL Server — 13. Это build/hash evidence; запуск приложений и БД не выполнялся. Старые manifests и проверки ниже являются историческими и не подтверждают текущую поставку.

## Исторические поставки

Прежняя локальная поставка Sub2Api с optional usage от 2026-11-08: `artifacts/delivery-tests/current/nuget/<Provider>` и полные комплекты `sdk/<Provider>/<RID>`. EF 10.0.14, SqlClient 7.1.1, Tokenizers 2.0.1; 11 собственных DLL. Штатный упаковщик подготовил пять Release-вариантов, три DLL/NuGet bundles и shared SqlServer; 42 metadata-теста прошли. Внешняя бинарная компиляция нового usage-примера и live usage ещё не проверены; [результаты usage](../../openspec/changes/sub2api-usage/tasks.md).

Последующая реализация Images доступна в исходниках и изолированной compile-check сборке; этот комплект для неё не обновлялся. Для передачи потребителю требуется отдельно разрешённый штатный упаковщик и проверка binary consumer, без ручной подмены DLL. [Изображения и результаты](../../openspec/changes/sub2api-images/tasks.md).

[Результаты базовой поставки05](../Plans/sub2api-connector-2026-11-06-(completed)/05-acceptance/results.md) фиксируют прежние manifests, внешний locked restore/compile и Windows tests. Live OAuth05.03 подтвердил JSON→новый процесс→SSE с сохранением истории и без replay; Linux runtime остаётся непроверенным. Следующие датированные сведения относятся к прежним поставкам.

Поставка catalog/lifecycle/recovery для 01A от 11.10.2026: `artifacts/assistant01a-delivery-20261011-coherent/SqlServer`, manifest SHA256 `5fd8ddabe234857a68a79d49a74079e384920e7a122af7536dc54b7b97d9206a`. Это отдельный целый schema3 комплект с exact EF 10.0.12 / SqlClient 7.0.2, прошедший external locked restore/compile для трёх SQL Server RID. [Фактический API](30-dialog-catalog-and-recovery.md), полное evidence (история Git) и ограничения приёмки; в Ledger этот комплект не принят автоматически, его 01A остаётся In Progress. Следующие разделы описывают общий механизм поставки.

## Подключение

AgentBridge, выбранный модуль БД и его migrations assembly, EFCoreLibrary с maintenance и HttpClientLibrary поставляются своими DLL. Сторонние Microsoft/System/Azure и другие зависимости подключаются через PackageReference импортируемого файла. Публикация наших библиотек в NuGet не требуется.

После свежей подготовки PostgreSQL DLL/NuGet комплект размещается в `artifacts/delivery-tests/current/nuget/PostgreSql`. Он содержит только PostgreSQL-модуль и миграции. Скопируйте весь комплект и импортируйте его **после** остальных PackageReference:

SQL Server комплект готовится отдельно в `artifacts/delivery-tests/current/nuget/SqlServer` с собственными provider/migrations/SqlClient dependencies. Пример ниже показывает PostgreSQL; для MSSQL нужно выбрать целый SqlServer bundle. Смешивать bundles нельзя.

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <RuntimeIdentifier>win-x64</RuntimeIdentifier>
</PropertyGroup>
<!-- Здесь собственные PackageReference приложения. -->
<Import Project="vendor/AgentBridge/AgentBridge.Delivery.props" />
```

```text
AgentBridge/
  lib/                            11 собственных DLL и доступные XML
  AgentBridge.Delivery.props      общий импорт и проверки
  AgentBridge.References.props    только локальные Reference/HintPath
  AgentBridge.Dependencies.props  обязательные exact PackageReference
  delivery.manifest.json          schema3, SHA256, package roots/source graphs
```

Текущая closure включает AgentBridge.Sub2Api.dll через Integration вместе с сохранённой AgentBridge.CodexLb.dll. Выбор DI не исключает второй адаптер из поставки. Sub2Api поддерживает доступ, manifest/settings и JSON/SSE generation с полным контекстом; compact остаётся Unsupported. Новый состав проверен на05.02; результаты прежних датированных поставок учитываются отдельно.

Матрица подготовки — PostgreSQL и SQL Server win-x64/linux-x64/linux-arm64, с отдельным bundle каждого provider. Собственные DLL совпадают для RID; зависимости выбирает NuGet/SDK. Новые PostgreSQL-комплекты после этой правки не создавались; cross-build не подтверждает runtime.

Текущий импорт требует TargetFramework=net10.0. Он задаёт все поддержанные RuntimeIdentifiers, RestorePackagesWithLockFile и CopyLocalLockFileAssemblies. Central package management требует отдельного варианта поставки и не поддерживается этим импортом. Полные DLL-комплекты остаются альтернативой; их формат описан в [документе28](28-provider-modules-and-shared-delivery.md).

## Зависимости и версии

[Assemble-NuGetDelivery.ps1](../../tests/Delivery/Build/Assemble-NuGetDelivery.ps1) сначала проверяет полный manifest каждого исходного SDK kit: hashes/size/case/paths/provenance и отсутствие лишних файлов. Наши DLL/XML сохраняются один раз, их bytes должны совпадать между RID. Пакетные roots вычисляются по прямым NuGet-зависимостям всех project libraries в исходном deps; учитывать только AgentBridge.dll недостаточно. Транзитивные зависимости восстанавливает NuGet.

Required PackageReference и exact versions формируются из SDK graph выбранного provider: EF Core/Relational, Npgsql либо SQL Server/SqlClient, Microsoft.Extensions, tokenizer/data и прочие прямые зависимости локальных библиотек. Состав не подбирается вручную по DLL.

Все roots задаются exact диапазоном `[version]`. Если приложение уже указало тот же пакет с minimum version, равной проверенной версии, импорт приводит её к exact без дубликата. Иная версия, удалённый обязательный пакет или повторный PackageReference отклоняются Error-only target до restore/build. Импорт не запускает скрипты, DLL, приложение или SQL.

При первом restore приложение создаёт собственный packages.lock.json, фиксирующий все прямые и транзитивные версии/content hashes. При существующем lock импорт включает RestoreLockedMode. Обычная проверка:

```powershell
dotnet restore .\Application.csproj --locked-mode
```

После намеренного обновления комплекта или зависимостей пересоздайте lock штатным NuGet restore, проверьте изменения и снова выполните locked restore:

```powershell
dotnet restore .\Application.csproj --force-evaluate -p:RestoreLockedMode=false
dotnet restore .\Application.csproj --locked-mode
```

Не редактируйте generated props, manifests или locks вручную. Упаковщик требует новый destination и отдельное разрешение точной команды. Сам он не выполняет restore и не загружает DLL. Schema3 содержит hashes собственных файлов, обязательные package roots и исходный resolved package graph каждого RID; это provenance, а не deps приложения.

## TelegramCodexRelayBot и проверка

Бот импортирует libs/AgentBridge.props из Infrastructure/host/tests. Он сохраняет default win-x64 на Windows и linux-x64 на Linux; linux-arm64 задаётся явно. Повторный Microsoft.EntityFrameworkCore.SqlServer PackageReference из Infrastructure удалён: его добавляет комплект. В libs/AgentBridge осталось 23 файла/1,03 МиБ вместо 140 файлов/81,68 МиБ полной общей поставки. В lib — 10 DLL и 9 доступных XML; базовый EFCoreLibrary не поставлял XML, новых файлов для него не создавалось.

В трёх проектах бота созданы packages.lock.json, включающие разрешение для трёх RID. Dockerfile копирует host/Infrastructure locks до restore и использует --locked-mode; контейнерная сборка не запускалась.

Проверка 2026-10-08: 38 metadata tests, включая 8 новых проверок local/package closure, и 113 изолированных bot tests пройдены, 0 failed/skipped. Сборки бота для трёх RID и пяти внешних DLL/NuGet consumers прошли без предупреждений и ошибок; locked restore всех вариантов успешен. Методы внешних consumers не исполнялись.

В пяти consumer outputs все managed/native/resources исходной SDK closure совпали по SHA256: SQL Server 70/68/67 файлов, SQLite39, PostgreSQL34. В bot outputs совпали 55/54/53 файла; остальные базовые сборки предоставляет shared framework и они отсутствуют в runtime graph приложения. Проверка MSBuild допускает одинаковую app version и отклоняет другую version, удалённый/дублированный пакет и неподдержанный RID.

Это compile/metadata и изолированная проверка. Бот, Docker, БД, SQL, реальные Telegram/codex-lb и Linux runtime не запускались; native loading и реальные provider операции этими проверками не подтверждены.

## Комплект для AquaByte Ledger, 2026-10-10

Отдельная новая поставка: `artifacts/ledger-delivery-20261010-ef10.0.12-sql7.0.2/SqlServer`. Старая `artifacts/nuget-delivery/SqlServer` не заменялась. Рядом находятся `sdk/SqlServer/<RID>` с полной runtime closure и `evidence` с consumer assets/deps/locks. Подробный отчёт и hashes — `README.md` и `SHA256SUMS.txt` в корне новой поставки.

Целевой комплект: net10.0, EF Core/Relational/SqlServer 10.0.12, Microsoft.Data.SqlClient 7.0.2, обязательные Microsoft.Extensions и Bcl.Memory 10.0.12, Tokenizers/data 2.0.0. Все 12 direct roots сформированы упаковщиком из нового SDK graph и сохранены как exact constraints. IdentityModel/Jwt разрешены в 8.16.0. SQL Server maintenance пересобран с assembly reference SqlClient 7.0.0.0; base repository/UoW API 0.0.5 и HTTP API/FileVersion 0.0.0.5 сохранены. HTTP net8.0 сохраняет Logging.Abstractions 10.0.2 и проходит собственные проверки.

SqlClient 7 не включает прежний NativeInterop/libmsalruntime.so в эту closure. Windows получает SNI.runtime 6.0.2 и один native SNI asset; оба Linux RID не имеют native assets в SDK-selected SQL Server graph. Metadata checks проверяют полный фактический manifest/deps, а ELF negative controls используют явно синтетические headers обеих архитектур.

Проверены 166 EF maintenance, 58 HTTP на каждом TFM, 359 isolated persistence, 414 CodexLb и 42 delivery metadata теста; внешний binary consumer прошёл ещё 3 Windows-теста strict DI/закрытого SQL provider/repository/UoW и HTTP stub. Consumer копируется из `tests/Delivery/Compatibility` вне всех repo, без ProjectReference. Его combined graph включает EF Design/Tools/InMemory 10.0.12 и неизменные Serilog-пакеты P00; все три RID проходят build и locked restore. По собственному consumer deps проверены 268/267/267 runtime/native/resource assets и их SHA256 относительно package originals либо локальных DLL. Отдельный direct SqlClient 6.1.6 отклоняется exact validation до восстановления пакетов.

Это подготовленная контрактная поставка для последующего принятия P00. AquaByte Ledger не изменялся; его combined restore/build и бизнес-регрессия не выполнялись. Native loading, настоящие SQL connection/transactions/backup/restore/migrations, Linux runtime и реальные интеграции остаются непроверенными. L1 в Ledger не отмечен закрытым.
