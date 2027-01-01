using System;

namespace Babel14.Services;

// USD per million input / output tokens, 2026-12-31. Refresh from openrouter.ai/api/v1/models
// and commandcode.ai/docs/plans/goat, checking exact /chat/completions IDs against /provider/v1/models.
public sealed class Models
{
    public readonly record struct Choice(string Id, string Label);

    public static readonly Models OpenRouter = new(new Choice[]
    {
        new("google/gemma-4-31b-it:free", "Gemma 4 31B - free"),
        new("google/gemma-4-26b-a4b-it:free", "Gemma 4 26B - free"),
        new("qwen/qwen3.7-flash", "Qwen 3.7 Flash - $0.03 / $0.13 per 1M - recommended"),
        new("deepseek/deepseek-v4.1-flash", "DeepSeek V4.1 Flash - $0.05 / $0.24 per 1M"),
        new("google/gemini-2.5-flash-lite", "Gemini 2.5 Flash Lite - $0.10 / $0.40 per 1M"),
        new("openai/gpt-4.1-nano", "GPT-4.1 Nano - $0.10 / $0.40 per 1M"),
        new("qwen/qwen3-235b-a22b-2507", "Qwen 3 235B 2507 - $0.09 / $0.55 per 1M"),
        new("qwen/qwen3.8-flash", "Qwen 3.8 Flash - $0.15 / $0.47 per 1M"),
        new("openai/gpt-4o-mini", "GPT-4o Mini - $0.15 / $0.60 per 1M"),
        new("google/gemini-3.1-flash-lite", "Gemini 3.1 Flash Lite - $0.25 / $1.50 per 1M"),
    });

    public static readonly Models CommandCode = new(new Choice[]
    {
        new("Qwen/Qwen3.7-Flash", "Qwen 3.7 Flash - $0.03 / $0.13 per 1M - recommended"),
        new("tencent/hy4.1-flash", "Tencent Hy4.1 Flash - $0.07 / $0.281 per 1M"),
        new("thinkingmachines/inkling-2-mini", "Inkling 2 Mini - $0.075 / $0.30 per 1M"),
        new("meta/muse-ember-1.1", "Muse Ember 1.1 - $0.07 / $0.35 per 1M"),
        new("stepfun/Step-3.5-Flash", "Step 3.5 Flash - $0.09 / $0.30 per 1M"),
        new("mistral/mistral-5-nano", "Mistral 5 Nano - $0.105 / $0.30 per 1M"),
        new("xiaomi/mimo-v2.6-flash", "MiMo V2.6 Flash - $0.14 / $0.28 per 1M"),
        new("z-ai/glm-5.3-flash", "GLM-5.3 Flash - $0.15 / $0.50 per 1M"),
        new("Qwen/Qwen3.8-Flash", "Qwen 3.8 Flash - $0.16 / $0.47 per 1M"),
        new("deepseek/deepseek-v4.1-flash", "DeepSeek V4.1 Flash - $0.15 / $0.60 per 1M off-peak"),
    });

    public static readonly Models OpenAI = new(new Choice[]
    {
        new("gpt-6-luna", "GPT-6 Luna - $0.10 / $0.50 per 1M"),
    });

    public static Models? ForProvider(int provider) => provider switch
    {
        0 => OpenRouter,
        1 => CommandCode,
        3 => OpenAI,
        _ => null,
    };

    public readonly Choice[] All;
    public readonly string[] Labels;
    public int CustomIndex => All.Length;

    private Models(Choice[] choices)
    {
        All = choices;
        Labels = new string[All.Length + 1];
        for (var i = 0; i < All.Length; i++)
            Labels[i] = All[i].Label;
        Labels[^1] = "Custom - enter model slug";
    }

    public int Pick(string? id, ref bool manual)
    {
        var index = IndexOf(id);
        manual |= index < 0;
        return manual ? CustomIndex : index;
    }

    public int IndexOf(string? id)
    {
        for (var i = 0; i < All.Length; i++)
        {
            if (string.Equals(All[i].Id, id, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }
}
