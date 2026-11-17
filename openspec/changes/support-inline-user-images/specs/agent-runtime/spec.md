## ADDED Requirements

### Requirement: Inline user images are independent of connector state
The built-in content inspector MUST distinguish unknown token cost from connector-bound opaque state. Closed-shape input_image parts in user messages containing nonempty valid base64 JPEG, PNG, GIF or WebP data URLs and optional detail auto, low or high MUST NOT require connector provenance. Other roles, remote URLs, files, unknown or duplicate fields and malformed image parts MUST remain conservative opaque inputs. Custom inspectors MUST retain their existing behavior by default.

#### Scenario: Photograph and continued history
- **WHEN** a new user image is submitted and its saved turn is used by a subsequent run
- **THEN** AgentRunner MUST preserve its canonical image data and allow provenance validation without inventing a marker for the photograph.
- **AND** foreign or unknown reasoning/compaction state MUST still fail before model dispatch.

#### Scenario: Unknown image budget
- **WHEN** a request contains an inline image
- **THEN** the token counter MUST retain HasOpaqueContent=true and EstimatedInputTokens=null, preserving known text tokens and the configured budget policy.

#### Scenario: Explicit foreign marker
- **WHEN** a request containing an otherwise valid image supplies a foreign or mismatched connector marker
- **THEN** the gateway MUST reject it before HTTP.

## MODIFIED Requirements

### Requirement: Подтверждение приложения для opaque модели
Для connector-bound opaque другой или неизвестной исходной selected модели MUST требоваться явное подтверждение порта приложения. Без подтверждения MUST возвращаться Unsupported без изменения выбора или истории. Валидные inline изображения пользователя MUST NOT требовать такого подтверждения только из-за неизвестной стоимости токенов.

#### Scenario: Проверка правила — Подтверждение приложения для opaque модели
- **WHEN** opaque имеет другую или неизвестную исходную selected модель
- **THEN** без подтверждения возвращается Unsupported и выбор с историей не меняются.
