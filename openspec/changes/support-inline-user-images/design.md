# Design

Add a conservative default method to IContextContentInspector for connector-bound content. Custom inspectors keep their existing opaque classification until they explicitly support the new distinction. The built-in parser exempts only closed-shape input_image parts in user messages, containing a nonempty valid base64 data URL with JPEG, PNG, GIF or WebP MIME and optional known detail. Unknown fields, duplicate fields, other roles, files and provider state remain bound.

Budget inspection keeps the existing HasOpaqueContent behavior, nullable full estimate and server validation. Provenance/model compatibility guards use the new classification for new and saved inputs. Canonical bytes are not removed or rewritten.
