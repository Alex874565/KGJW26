/// <summary>Authored story beats from Docs/Story-Script.md — kept in code so Rebuild Level Recipes stays in sync.</summary>
public static class StoryScripts
{
    public const string Title = "The Christmas Flee: Feathers and Souls";
    public const string TitleShort = "The Christmas Flee";

    /// <summary>Authored level text, or the script pack when the asset field is empty.</summary>
    public static string ForLevel(LevelDefinition level)
    {
        if (level == null)
            return Prologue;
        if (!string.IsNullOrWhiteSpace(level.story))
            return level.story;

        string name = level.displayName ?? "";
        string next = level.nextScene ?? "";
        if (name.IndexOf("Prologue", System.StringComparison.OrdinalIgnoreCase) >= 0
            || next == "Day1")
            return Prologue;
        if (name.IndexOf("Act 1", System.StringComparison.OrdinalIgnoreCase) >= 0
            || next == "Day2")
            return Act1;
        if (name.IndexOf("Act 2", System.StringComparison.OrdinalIgnoreCase) >= 0
            || next == "Day3")
            return Act2;
        if (name.IndexOf("Act 3", System.StringComparison.OrdinalIgnoreCase) >= 0
            || string.IsNullOrEmpty(next))
            return Act3;
        return Prologue;
    }

    public static string EndingForLevel(LevelDefinition level)
    {
        if (level == null)
            return "";
        if (!string.IsNullOrWhiteSpace(level.endingStory))
            return level.endingStory;

        string name = level.displayName ?? "";
        string next = level.nextScene ?? "";
        if (name.IndexOf("Act 1", System.StringComparison.OrdinalIgnoreCase) >= 0 || next == "Day2")
            return Act1Ending;
        if (name.IndexOf("Act 2", System.StringComparison.OrdinalIgnoreCase) >= 0 || next == "Day3")
            return Act2Ending;
        if (name.IndexOf("Act 3", System.StringComparison.OrdinalIgnoreCase) >= 0 || string.IsNullOrEmpty(next))
            return Act3Ending;
        return "";
    }

    public const string MenuPast =
        "Preserves every memory of our world. Is able to bring the songs of past deeds back.";
    public const string MenuPresent =
        "Is the most sensitive to outside world. Can interact with objects and affect them.";
    public const string MenuFuture =
        "The one who foresees the fate. Is capable of recreating objects to exist in the future.";

    public const string Prologue =
        "[Dark]\n"
        + "Narrator: You hear \"Carol of the Bells\" playing softly behind the door...\n\n"
        + "[Light]\n"
        + "Narrator: As you enter the room, you glance over all the Christmas decorations that were brought here for the rehearsal. The lights above you blink gently. You feel this comforting, almost soothing atmosphere...\n\n"
        + "You: So, why did you bring us here today?\n\n"
        + "Holly: To show you what we already prepared for the Musical, of course! Look, that is my costume. I upgraded it a little.\n\n"
        + "You: ...\n\n"
        + "Narrator: Your friends give you a slightly confused look.\n\n"
        + "Holly: Have you been to this Musical before?\n\n"
        + "You: I heard about it... I am not very familiar with it, unfortunately.\n\n"
        + "Holly: Really? You're not familiar with \"The Christmas Flee\"?\n\n"
        + "You: ...Well, I would say I know more about Christmas Tree, but not Flee...\n\n"
        + "Holly: Ah, it's okay! I love this story, so I am more than happy to tell it again!\n\n"
        + "Holly: I think it was based off \"A Christmas Carol\" by Dickens. But it is rather an alternative story than identical one...\n\n"
        + "Holly: So, once upon a time the border of Spirit Realm was damaged, right before Christmas. That led to Guardians of Time ending up in the human world...\n\n"
        + "Holly: And so, Past, Present and Future found themselves on Earth, being unable to return to their home. And a spirit really shouldn't wander around human world, you know?\n\n"
        + "You: ...\n\n"
        + "[Cutscene]\n"
        + "Holly: The Wrath of Mankind is a very destructive creature. The world is never completely at peace, so it constantly feeds on our apathy. Before that, spirits would live among the humans. But today Wrath is far more stronger than them. Strong enough to consume all the three Spirits unless they manage to escape.\n\n"
        + "Holly: But it is not that easy to return to their realm. As they were searching for a way, they realised that in order to return home safe and sound they have to revive the Soul of Christmas.\n\n"
        + "You: Revive... Soul of Christmas..?\n\n"
        + "[CutsceneOff]\n"
        + "Holly: Yes! The Wrath would never leave them alone. So now the Spirits have to search for Shards of the Soul. And they have only three days. Once it is their fourth day on the Earth, they won't have the power to escape from the Wrath anymore...\n\n"
        + "Holly: This Musical is supposed to sing about the importance of unity. All three Spirits are different and powerful enough. Yet they would never be able to get back without each other.\n\n"
        + "[Cutscene]\n"
        + "Holly: Even when the previous deeds already begin to decay, the Past preserves every memory that our World holds. It constantly carries the burdens of humanity like some old books.\n\n"
        + "[Cutscene]\n"
        + "Holly: Although the Future shall never be able to open its eyes, it is the only one who foresees the fate that awaits you. As it is still forming, it might have slightly different view of our world...\n\n"
        + "[Cutscene]\n"
        + "Holly: The Present is probably the most sensitive Spirit when it comes to our world. It cannot be aware of past nor future, but it has some power over what is happening now.\n\n"
        + "You: ...\n\n"
        + "You: okay... I think it would be interesting to watch this musical after all.\n\n"
        + "Holly: Great! You won't regret it, I promise.";

    public const string Act1 =
        "Narrator: Right before Christmas, the Spirits of Time found themselves in the outside world. As they grew weaker, they were unable to keep their human form.\n\n"
        + "Narrator: Today is the 22nd of December. The Christmas is approaching. Once it is gone, the Gates to the Spirit Realm will be closed.\n\n"
        + "Narrator: But Spirits are not meant to exist in a human world. Their home is preserved from the abundance of destructive emotions that permeate the Earth.\n\n"
        + "Narrator: You shall return home in three days. Once you see the fourth sunrise, you will no longer guard this world...\n\n"
        + "Narrator: ...\n\n"
        + "Narrator: You feel an evil presence watching over you...\n\n"
        + "Narrator: ...\n\n"
        + "Narrator: The Spirit of Christmas is the catalyst between our worlds. Since you cannot enter your home, it must be damaged again. You shall collect the Souls of Joy, Kindness and Love in order to reconstruct it.\n\n"
        + "Musical: On the first day, the Spirits found themselves in the greatness of local city centre. Yet, this time it seems to be deprived of Joy...\n\n"
        + "Narrator: The Present can interact with any objects that are here. The Past holds memory of previous years and can bring back some minor events. The Future might rewrite the story in order to make an object exist in the following years. Be careful. Since you took this form, you shall beware of dangers. Use your abilities to prevent or change what is coming.";

    public const string Act1Ending =
        "Narrator: The star on the Christmas tree seems to blink in an odd way. As you approach it, you see a shining shard of the essence you call Joy...";

    public const string Act2 =
        "Narrator: The Spirit Realm grows weaker every day. Yet, as you obtained the soul of Joy, your heart is filled with hope.\n\n"
        + "Musical: On the second Day, the Spirits stopped by an old Orphanage. They were caught by surprise: they are more than sure that in the past this place looked differently.";

    public const string Act2Ending =
        "Narrator: The feline couple stares directly at you. As you turn around, you see the black cat holding something that you were looking for, — and something you have expressed earlier, — Kindness.";

    public const string Act3 =
        "Narrator: The Christmas is almost here. You have only one day to return home. Keep in mind that there is no day four.\n\n"
        + "Musical: As the last day approached, a great, cold mansion caught the attention of Spirits. They remembered that this place was completely different before. As they entered the room, they felt the cold wind follow them, unsure of if it is the fault of Winter's or rather the heart of the mansion itself.";

    public const string Act3Ending =
        "Narrator: As the family agrees to dine in front of the fireplace together, the feeling of warmth washes over you, — yet the reason is not the winter slowly fade away, nor it is the fire before you. On the edge of the table shines the last shard you were looking for...\n\n"
        + "[Cutscene]\n"
        + "Narrator: As the Guardians of Time combine the Shards together, the Spirit of Christmas emerges from its radiance...\n\n"
        + "Narrator: Once the Wrath is struck with the deeds you have awakened in humanity, it is unable to pursue you anymore. In the end, you managed to flee from its destruction.\n\n"
        + "Musical: As the evening begins, their Christmas Flee is followed with sounds of the Christmas Carol... ♪";
}
