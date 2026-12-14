using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Tagged story beats: You / Holly / Musical / Narrator.</summary>
public static class StoryDialogue
{
    public enum Speaker
    {
        Narrator,
        You,
        Holly,
        Musical
    }

    public struct Beat
    {
        public Speaker speaker;
        public string text;
        /// <summary>Null keeps the current stage lighting. True/false switches dark screen.</summary>
        public bool? darkScreen;
        /// <summary>Null keeps cutscene visibility. True fades it in; false fades it out.</summary>
        public bool? showCutscene;
    }

    public static string DisplayName(Speaker speaker)
    {
        switch (speaker)
        {
            case Speaker.You: return "You";
            case Speaker.Holly: return "Holly";
            case Speaker.Musical: return "Musical";
            default: return "";
        }
    }

    public static Color PanelColor(Speaker speaker)
    {
        // Soft tint over the shared Container frame (speaker identity is in the name label).
        switch (speaker)
        {
            case Speaker.You: return new Color(1f, 0.94f, 0.86f, 1f);
            case Speaker.Holly: return new Color(0.9f, 1f, 0.92f, 1f);
            case Speaker.Musical: return new Color(1f, 0.9f, 0.96f, 1f);
            default: return Color.white;
        }
    }

    public static Color LabelColor(Speaker speaker)
    {
        switch (speaker)
        {
            case Speaker.You: return new Color(0.52f, 0.34f, 0.1f);
            case Speaker.Holly: return new Color(0.18f, 0.42f, 0.28f);
            case Speaker.Musical: return new Color(0.45f, 0.16f, 0.32f);
            default: return new Color(0.28f, 0.22f, 0.16f);
        }
    }

    /// <summary>Dialogue body on the light Container plate — Narrator needs strong contrast (no name tag).</summary>
    public static Color BodyColor(Speaker speaker)
    {
        switch (speaker)
        {
            case Speaker.You: return new Color(0.28f, 0.16f, 0.08f, 1f);
            case Speaker.Holly: return new Color(0.1f, 0.26f, 0.16f, 1f);
            case Speaker.Musical: return new Color(0.28f, 0.1f, 0.2f, 1f);
            default: return new Color(0.08f, 0.07f, 0.1f, 1f);
        }
    }

    /// <summary>
    /// Lines like <c>Holly: Hello</c>. Blank lines split beats. Untagged text continues the
    /// previous speaker, or Narrator when none yet. <c>[Dark]</c> / <c>[Light]</c> switch the
    /// stage. <c>[Cutscene]</c> / <c>[CutsceneOff]</c> fade the cutscene image.
    /// </summary>
    public static List<Beat> Parse(string story)
    {
        var beats = new List<Beat>();
        if (string.IsNullOrWhiteSpace(story))
        {
            beats.Add(new Beat { speaker = Speaker.Narrator, text = "" });
            return beats;
        }

        var normalized = story.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var current = Speaker.Narrator;
        bool haveSpeaker = false;
        var buffer = new System.Text.StringBuilder();
        bool? pendingDark = null;
        bool? pendingCutscene = null;

        void Flush()
        {
            string text = buffer.ToString().Trim();
            buffer.Length = 0;
            if (text.Length == 0 && !pendingDark.HasValue && !pendingCutscene.HasValue)
                return;
            beats.Add(new Beat
            {
                speaker = current,
                text = text,
                darkScreen = pendingDark,
                showCutscene = pendingCutscene
            });
            pendingDark = null;
            pendingCutscene = null;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                Flush();
                continue;
            }

            string trimmed = line.Trim();
            if (IsDarkDirective(trimmed, out bool dark))
            {
                Flush();
                pendingDark = dark;
                // A lone lighting cue still becomes a beat so the stage updates immediately.
                if (i + 1 >= lines.Length || string.IsNullOrWhiteSpace(lines[i + 1])
                    || IsStageDirective(lines[i + 1].Trim()))
                {
                    beats.Add(new Beat
                    {
                        speaker = Speaker.Narrator,
                        text = "",
                        darkScreen = dark
                    });
                    pendingDark = null;
                }
                continue;
            }

            if (IsCutsceneDirective(trimmed, out bool cutsceneOn))
            {
                Flush();
                pendingCutscene = cutsceneOn;
                if (i + 1 >= lines.Length || string.IsNullOrWhiteSpace(lines[i + 1])
                    || IsStageDirective(lines[i + 1].Trim()))
                {
                    beats.Add(new Beat
                    {
                        speaker = Speaker.Narrator,
                        text = "",
                        showCutscene = cutsceneOn
                    });
                    pendingCutscene = null;
                }
                continue;
            }

            if (TryParseTaggedLine(line, out var speaker, out string speech))
            {
                // A stage cue before this tag belongs to the new speaker's line.
                if (buffer.Length > 0)
                    Flush();
                current = speaker;
                haveSpeaker = true;
                buffer.Append(speech);
                continue;
            }

            if (!haveSpeaker)
            {
                current = Speaker.Narrator;
                haveSpeaker = true;
            }

            if (buffer.Length > 0)
                buffer.Append('\n');
            buffer.Append(line.TrimEnd());
        }

        Flush();
        if (beats.Count == 0)
            beats.Add(new Beat { speaker = Speaker.Narrator, text = normalized.Trim() });
        return beats;
    }

    static bool IsStageDirective(string trimmed)
    {
        return IsDarkDirective(trimmed, out _) || IsCutsceneDirective(trimmed, out _);
    }

    static bool IsDarkDirective(string trimmed, out bool dark)
    {
        dark = false;
        if (string.Equals(trimmed, "[Dark]", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Dark:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            dark = true;
            return true;
        }

        if (string.Equals(trimmed, "[Light]", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Light:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Light", StringComparison.OrdinalIgnoreCase))
        {
            dark = false;
            return true;
        }

        return false;
    }

    static bool IsCutsceneDirective(string trimmed, out bool show)
    {
        show = false;
        if (string.Equals(trimmed, "[Cutscene]", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Cutscene:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Cutscene", StringComparison.OrdinalIgnoreCase))
        {
            show = true;
            return true;
        }

        if (string.Equals(trimmed, "[CutsceneOff]", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "[NoCutscene]", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "CutsceneOff:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "CutsceneOff", StringComparison.OrdinalIgnoreCase))
        {
            show = false;
            return true;
        }

        return false;
    }

    static bool TryParseTaggedLine(string line, out Speaker speaker, out string speech)
    {
        speaker = Speaker.Narrator;
        speech = line;
        int colon = line.IndexOf(':');
        if (colon <= 0)
            return false;

        string tag = line.Substring(0, colon).Trim();
        if (!TryParseSpeaker(tag, out speaker))
            return false;

        speech = line.Substring(colon + 1).TrimStart();
        return true;
    }

    static bool TryParseSpeaker(string tag, out Speaker speaker)
    {
        if (string.Equals(tag, "You", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "Player", StringComparison.OrdinalIgnoreCase))
        {
            speaker = Speaker.You;
            return true;
        }

        if (string.Equals(tag, "Holly", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "Friend", StringComparison.OrdinalIgnoreCase))
        {
            speaker = Speaker.Holly;
            return true;
        }

        if (string.Equals(tag, "Musical", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "Play", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "Stage", StringComparison.OrdinalIgnoreCase))
        {
            speaker = Speaker.Musical;
            return true;
        }

        if (string.Equals(tag, "Narrator", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "Narration", StringComparison.OrdinalIgnoreCase))
        {
            speaker = Speaker.Narrator;
            return true;
        }

        speaker = Speaker.Narrator;
        return false;
    }
}
