# AI translation

[简体中文](ai-translation.md) · [Index](index.en.md)

Filter entries in the text workbench and send them to the separate AI page. Configure an OpenAI-compatible base URL, model and optional API key. Local servers such as LM Studio can use http://127.0.0.1:1234/v1; select a model actually loaded by your server. Use List models, then save settings. Endpoint capability detection runs when you click Refresh model limits; merely opening the page does not call a model.

Translate a small batch before a full queue. AI results remain candidates until accepted. Review warnings, accept suitable candidates and apply them to the source workbench, which creates a recoverable backup. BBCode, placeholders, newlines and surrounding whitespace are protected. Existing locked translations remain intact. Optional AI review creates additional requests.

Profiles and prompt templates are shared across projects. Import TXT/Markdown background or rules by dropping files on their fields. Import JSON/CSV/Markdown/text glossaries, review extracted candidates, and promote terms to preferred, admitted or other states. Translation memory can reuse eligible previous translations.

Pause saves the remaining queue. Closing an active AI task first pauses and saves it. Return to the page without losing drafts or recreating the UI. Switch projects to load the associated task; synchronize the current workbench selection when needed.

Usage & logs shows total, input and output Tokens / 词元 and total estimated amount across the full project history, with the latest 100 requests underneath. Cached and reasoning tokens are included in input/output, not added twice. Costs use each request's historical price. A zero price yields zero cost; unconfigured prices are not a billing quote. Use a consistent currency. Missing API usage is estimated and marked. Final billing is determined by the provider.

API keys use Windows user-bound encryption and are separate from dictionaries, project databases, request records and patches. Translation requests include selected source text and configured context, rules and terminology. Local resource processing does not require an AI service.
