using System;
using System.Collections.Generic;
using ModdingTools;
using UnityEngine;

/// <summary>
/// twinery.org file format to import into TOTS
/// </summary>
public class TweeFile
{
    public string StoryTitle;

    public string StartingPassageID;
    public Passage StartingPassageRef;

    public List<Passage> Passages = new List<Passage>();
    public Dictionary<string, Passage> PassageLookup = new Dictionary<string, Passage>();

    public class Passage
    {
        public class MenuOption
        {
            public string Text;
            public string NextPassageID;
            public Passage NextPassageRef;
        }

        public string ID;
        public string SpeakerID = "";
        public string Message = "";
        public List<MenuOption> MenuOptions = new List<MenuOption>();
        public List<string> Comments = new List<string>();
    }

    public void Parse(string filePath)
    {
        Passages.Clear();
        PassageLookup.Clear();

        string allText = System.IO.File.ReadAllText(filePath);
        // A passage starts with "::" at the start of a line. Anywhere else - a URL, a smiley - it is
        // part of the text. Whatever comes before the first passage belongs to none and is dropped.
        string[] chunks = System.Text.RegularExpressions.Regex.Split(allText, @"^::",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        string[] passages = new string[Math.Max(0, chunks.Length - 1)];
        Array.Copy(chunks, 1, passages, 0, passages.Length);
        for (var i = 0; i < passages.Length; i++)
        {
            var passage = passages[i];
            string[] lines = passage.Split(new char[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0)
            {
                if (i == 0)
                {
                    StoryTitle = string.Join("\n", lines, 1, lines.Length - 1).Trim();
                    continue;
                }
                else if (i == 1)
                {
                    // :: StoryData
                    // {
                    //     "ifid": "CEDE849B-B7FC-4128-A660-AB31A5A55627",
                    //     "format": "Harlowe",
                    //     "format-version": "3.3.9",
                    //     "start": "Root MyTale",
                    //     "zoom": 1
                    // }

                    foreach (string line in lines)
                    {
                        if (line.Trim().StartsWith("\"start\"", StringComparison.OrdinalIgnoreCase))
                        {
                            string[] parts = line.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length == 2)
                            {
                                StartingPassageID = parts[1].Replace("\"", "").Replace(",", "").Trim();
                                // Console.WriteLine("Starting passage ID: " + StartingPassageID);
                                break;
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(StartingPassageID))
                    {
                        Debug.LogError("Could not get starting passage ID!");
                    }

                    continue;
                }

                //:: Dialogue Orlo1_1 {"position":"525,675","size":"100,100"}
                //Orlo: Why hullo $PlayerName!
                //
                //[[Hello!->Dialogue Orlo1_2]]
                //
                //
                //<!--Emote:Greet-->
                //<!--CameraShot:R_Close_Shot-->

                string title = lines[0].Trim();
                if (title.Contains('{', StringComparison.OrdinalIgnoreCase))
                {
                    title = title.Substring(0, title.IndexOf('{', StringComparison.CurrentCultureIgnoreCase)).Trim();
                }


                Passage newPassage = new Passage();
                newPassage.ID = title;
                Passages.Add(newPassage);
                PassageLookup[title] = newPassage;


                for (int j = 1; j < lines.Length; j++)
                {
                    string line = lines[j].Trim();
                    if (line.StartsWith("[[", StringComparison.OrdinalIgnoreCase) &&
                        line.EndsWith("]]", StringComparison.CurrentCultureIgnoreCase))
                    {
                        string optionText = line.Substring(2, line.Length - 4).Trim();
                        Passage.MenuOption menuOption = new Passage.MenuOption();
                        SplitLink(optionText, out menuOption.Text, out menuOption.NextPassageID);
                        newPassage.MenuOptions.Add(menuOption);
                    }
                    else if (line.StartsWith("<!--", StringComparison.OrdinalIgnoreCase) &&
                             line.EndsWith("-->", StringComparison.CurrentCultureIgnoreCase))
                    {
                        //<!--Emote:Greet-->
                        //<!--CameraShot:R_Close_Shot-->
                        string optionText = line.Substring(4, line.Length - 7).Trim();
                        newPassage.Comments.Add(optionText);
                    }
                    else if (!string.IsNullOrEmpty(line))
                    {
                        //Orlo: Why hullo $PlayerName!
                        //Oh, it also goes to new lines

                        if (string.IsNullOrEmpty(newPassage.Message))
                        {
                            int colonIndex = line.IndexOf(':');
                            if (colonIndex > 0)
                            {
                                newPassage.SpeakerID = line.Substring(0, colonIndex).Trim();
                                newPassage.Message = line.Substring(colonIndex + 1).Trim();
                            }
                            else
                            {
                                newPassage.Message = line;
                            }
                        }
                        else
                        {
                            newPassage.Message += "\n" + line;
                        }

                    }
                }

                if (string.IsNullOrEmpty(newPassage.ID))
                {
                    Debug.LogError("Passage with empty ID!");
                }
            }
        }

        if (string.IsNullOrEmpty(StartingPassageID))
        {
            Debug.LogError("Starting passage ID is empty!");
        }
        else if (!PassageLookup.TryGetValue(StartingPassageID, out StartingPassageRef))
        {
            Debug.LogError("Could not find starting passage: " + StartingPassageID);
        }

        // Translate Twine-style $variables (usable/testable in Twinery) into the Articy text
        // expressions the game understands, e.g. "$player" -> "[Player.Name]".
        foreach (var passage in Passages)
        {
            passage.Message = ApplyVariableReplacements(passage.Message);
            foreach (var option in passage.MenuOptions)
            {
                option.Text = ApplyVariableReplacements(option.Text);
            }
        }

        // Link menu options to passages
        foreach (var passage in Passages)
        {
            for (var i = 0; i < passage.MenuOptions.Count; i++)
            {
                var option = passage.MenuOptions[i];
                if (string.IsNullOrEmpty(StartingPassageID))
                {
                    Debug.LogError("Next passage id is empty for passage " + passage.ID + " and option: " + i + " text: " + option.Text);
                }
                else if (PassageLookup.TryGetValue(option.NextPassageID, out Passage nextPassage))
                {
                    option.NextPassageRef = nextPassage;
                }
                else
                {
                    Debug.LogError(
                        $"Could not find passage for menu option: {option.NextPassageID} in passage: {passage.ID}");
                }
            }
        }
    }

    /// <summary>
    /// Splits the inside of a link into the words the player sees and the passage it goes to, in all
    /// four forms Twine writes: <c>[[Target]]</c>, <c>[[Text-&gt;Target]]</c>, <c>[[Target&lt;-Text]]</c>
    /// and <c>[[Text|Target]]</c>. As in Twine, the rightmost <c>-&gt;</c> or the leftmost <c>&lt;-</c>
    /// is the separator, and only without an arrow is the first <c>|</c>.
    /// </summary>
    private static void SplitLink(string link, out string text, out string target)
    {
        int right = link.LastIndexOf("->", StringComparison.Ordinal);
        int left = link.IndexOf("<-", StringComparison.Ordinal);
        int pipe = link.IndexOf('|');

        if (right >= 0 && (left < 0 || right > left))
        {
            text = link.Substring(0, right).Trim();
            target = link.Substring(right + 2).Trim();
        }
        else if (left >= 0)
        {
            target = link.Substring(0, left).Trim();
            text = link.Substring(left + 2).Trim();
        }
        else if (pipe >= 0)
        {
            text = link.Substring(0, pipe).Trim();
            target = link.Substring(pipe + 1).Trim();
        }
        else
        {
            text = link;
            target = link;
        }
    }

    /// <summary>
    /// Maps Twine-style <c>$variable</c> tokens (what authors write and can preview in Twinery)
    /// to the Articy text expressions the game resolves at runtime. Matching is case-insensitive and
    /// word-bounded so <c>$player</c> is replaced but <c>$playerHome</c> is left untouched.
    /// </summary>
    private static readonly Dictionary<string, string> VariableReplacements =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "player", "[Player.Name]" },
        };

    private static string ApplyVariableReplacements(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        foreach (var pair in VariableReplacements)
        {
            // \$player\b, case-insensitive; avoids matching longer names like $playerHome.
            text = System.Text.RegularExpressions.Regex.Replace(
                text,
                @"\$" + System.Text.RegularExpressions.Regex.Escape(pair.Key) + @"\b",
                pair.Value.Replace("$", "$$"), // protect '$' in the replacement from Regex substitution
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        return text;
    }
}