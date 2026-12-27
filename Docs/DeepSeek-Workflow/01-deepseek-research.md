# DeepSeek coding workflow research

## Scope

This note covers the official DeepSeek API as documented at research time. A coding application may expose different controls or run a locally hosted model. Record the actual provider, model ID, version if available, context limit and tool support before applying API-specific settings. Recheck the linked documentation when changing models.

## Verified API behavior

- DeepSeek lists model IDs and capabilities on its [Models & Pricing page](https://api-docs.deepseek.com/quick_start/pricing/). At research time it lists deepseek-flash and deepseek-v4-pro. Model aliases and pricing can change. The page is the source of truth for current availability.
- [Thinking Mode](https://api-docs.deepseek.com/guides/thinking_mode/) documents thinking enabled by default, effort controls and model-specific parameter behavior. Thinking mode ignores temperature, presence_penalty and frequency_penalty. Do not assume a low temperature fixes a coding loop. Start with high effort for complex diagnosis and compare results and cost against lower effort for routine edits.
- With Chat Completions requests carrying tools, the API requires the prior assistant reasoning_content to be passed back in subsequent requests, including turns with no tool call. Preserve the API message fields through the client loop as documented. Without tools, this field need not be returned. Handle tool results and IDs according to the [Tool Calls guide](https://api-docs.deepseek.com/guides/tool_calls/). This is an integration concern for the harness. Do not ask the model to print private reasoning in the project.
- [Context Caching](https://api-docs.deepseek.com/guides/kv_cache/) is automatic for the hosted API and uses persisted matching prefixes. Keep stable project instructions and relevant reference material near the front of repeated requests, then append task-specific details. Cache hits are not guaranteed and caching does not give the model access to files omitted from its context.
- For machine-readable output, [JSON Output](https://api-docs.deepseek.com/guides/json_mode/) requires response_format set to json_object and an explicit JSON instruction in the prompt. Include an example, allow sufficient output tokens and validate the response. Empty content is possible. Markdown tasks do not need JSON mode.
- [Chat Completions reference](https://api-docs.deepseek.com/api/create-chat-completion/) defines current request parameters. The [R1 repository](https://github.com/deepseek-ai/DeepSeek-R1) has separate recommendations for older R1 models. Do not transfer those settings blindly to newer hosted models.

## Practical instructions for this repository

These are workflow recommendations, not claims that DeepSeek guarantees correct code.

1. Give the agent one bounded outcome, relevant file paths, current behavior, expected behavior and measurable acceptance tests. Include Unity and package versions from ProjectSettings/ProjectVersion.txt and Packages/manifest.json.
2. Tell it to read AGENTS.md, the applicable RC Sprint study and existing code before editing. Supply only relevant excerpts and current diagnostics. Keep stable context first and current task details last.
3. Require inspection of existing changes and a short plan. Ask for a small implementation and actual compile/test results. Separate assumptions and unverified claims from observed evidence.
4. Use tools to read code and run permitted checks. If tools are unavailable, request a patch and exact verification commands, and label them unverified. Never claim a compile passed without a result.
5. On failure, capture the exact error and reproduction, inspect the implicated code and change a specific hypothesis. After two attempts with the same failure, stop repeating edits, summarize evidence and try a different diagnostic. Escalate unresolved blockers with logs.
6. Record confirmed root cause, fix, verification and prevention in the project error log. Search it before retrying similar failures. Do not record speculative causes as established facts.
7. Review the diff for scope, input and ownership boundaries, runtime allocation, frame-rate dependence and regressions. Run the relevant Unity checks and device tests. Mark untested behavior explicitly.

## Evaluation method

Compare prompts on the same small tasks, such as steering return-to-center, a thin-block collision test and a two-touch release bug. Track compile success, acceptance tests, regressions, number of repeated attempts, elapsed time and token usage. Run each task several times when practical. Keep model and tool versions fixed while comparing prompts. Use observed results to revise instructions.

## Prompt skeleton

~~~text
Task: Implement [one outcome] in ARPartyGame.
Read AGENTS.md, [relevant research file], [existing code] and Docs/ERRORS.md.
Current behavior: [observed facts and exact reproduction].
Expected behavior: [measurable outcome].
Scope: [allowed files]; preserve unrelated changes.
Verification: [specific compile/test/device checks].
If a check fails, report the exact error, inspect the cause and avoid repeating an unchanged attempt.
Record verified fixes in the error log. Report changes, test results and remaining uncertainty.
~~~

No prompt replaces source inspection, compilation or playtesting. Do not send secrets or proprietary assets to an external model without authorization.
