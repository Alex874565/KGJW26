using System.Collections.Generic;
using UnityEngine;

// The serialized order is shared by the boards and Level Studio. Append new icons at the end.
public enum PieceIcon
{
    None, StarSock, MoonSock, Hook, Berry, Mint, Bed, Window, Stove, Train, Kite,
    Apple, Kennel, Child, Key, Lock, Logs, Matches, Hearth, Fire, Chair, Table,
    Dinner, Garland, BellCar, Wagon, Handbell, Drawing, Beam, Kindness, Love, Shelf,
    Threshold, Plate, Arch, Stairs, Speaker, Joy, Snowman, Lights, Supper, Carrots,
    Fence, Awning, Shop, BrokenFloor, SnowPile, SnowmanBase, Carrot
}

public static class PuzzleIcons
{
    static readonly Dictionary<(PieceIcon, int), Sprite> cache = new Dictionary<(PieceIcon, int), Sprite>();
    const string Keys = "dkbrRpowsgGtiyY";
    static readonly Color32[] Palette =
    {
        new Color32(53,34,41,255), new Color32(87,53,46,255), new Color32(166,99,61,255),
        new Color32(157,40,52,255), new Color32(217,70,62,255), new Color32(245,148,128,255),
        new Color32(235,117,43,255), new Color32(255,244,208,255), new Color32(180,206,212,255),
        new Color32(33,91,78,255), new Color32(62,151,111,255), new Color32(75,151,174,255),
        new Color32(51,76,108,255), new Color32(218,151,47,255), new Color32(255,220,104,255)
    };

    public static Sprite Get(PieceIcon icon, int parts = 0)
    {
        // Only assembled features that change the drawing need another cached sprite.
        parts &= icon == PieceIcon.SnowmanBase ? 63 : icon == PieceIcon.Hearth ? 1 : 0;
        if (cache.TryGetValue((icon, parts), out var sprite) && sprite != null)
            return sprite;

        string[] rows = Pattern(icon, parts).Split('/');
        int width = 0;
        foreach (var row in rows) width = Mathf.Max(width, row.Length);
        width += 2;
        int height = rows.Length + 2;
        var pixels = new Color32[width * height];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                int color = Keys.IndexOf(rows[y][x]);
                if (color < 0) continue;
                int at = (height - 2 - y) * width + x + 1;
                pixels[at] = Palette[color];
                if (pixels[at - 1].a == 0) pixels[at - 1] = Palette[0];
                if (pixels[at + 1].a == 0) pixels[at + 1] = Palette[0];
                if (pixels[at - width].a == 0) pixels[at - width] = Palette[0];
                if (pixels[at + width].a == 0) pixels[at + width] = Palette[0];
            }
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = icon.ToString(), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f,
            Mathf.Max(width, height), 0, SpriteMeshType.FullRect);
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        cache[(icon, parts)] = sprite;
        return sprite;
    }

    static string Pattern(PieceIcon icon, int parts)
    {
        switch (icon)
        {
            case PieceIcon.Speaker: return "bbbbbbbbb/bkkkkkkkb/bkkssskkb/bkksiskkb/bkkssskkb/bkkkkkkkb/bkkiiikkb/bkiittikb/bkitttikb/bkitttikb/bkiittikb/bkkiiikkb/bbbbbbbbb";
            case PieceIcon.Joy: return ".....Y...../....wYY..w./....wYY..../...wwYYy.../.YYwwYYyyy./wYYwYYYYyyo/.YYYYYYyyo./...YYYyo.../..w.YYy..../....YYy..../.....y.....";
            case PieceIcon.Snowman: return Snowman(63);
            case PieceIcon.SnowmanBase: return Snowman(parts);
            case PieceIcon.Lights: return "gg........gg/.gg......gg./..ggg..ggg../.r..gggg..g./.R..y..i..G./.p..Y..t..w./....w..s....";
            case PieceIcon.Supper: return "....w..w..../...w....w.../....w..w..../....YYYY..../..ybbbbbyy../.ybbboobbyy./.ybooooobyy./wwwggGggwwww/.ssssssssss./..iiiiiiii..";
            case PieceIcon.Carrots: return "..Gg..GG.Gg./.gGg.Gg.gGg./..G..g...G../.oYoooYooyo./.oboobooboo./bbbbbbbbbbbb/bkkkkkkkkkkb/bybbbbbbbbyb/bkkkkkkkkkkb/bbbbbbbbbbbb";
            case PieceIcon.Carrot: return "......G.G./.....gGGg./......ggGG/....oooG../...oYYoo../..oYooob../..ooobb.../.oYob...../.oob....../ob........";
            case PieceIcon.StarSock: return "...wwwwwww/...sssssss/....RRRRr/....RRYRr/....YYYYY/....RYYYr/...RRYrYr/.wRRRRRRr/wwRRRRRrr/ssrrrrrr";
            case PieceIcon.MoonSock: return "...wwwwwww/...sssssss/....tttti/....tYYti/....YYtti/....YYtti/...ttYYYY/.wtttttti/wwtttttii/ssiiiiii";
            case PieceIcon.Hook: return ".bbbbbbb/bbbYYYbbb/kkkkykkkk/....y/...Yy..Y/...YYyyY/....YYY";
            case PieceIcon.Berry:
            case PieceIcon.Mint:
                return icon == PieceIcon.Berry
                    ? "....wwRR/R..wwRRRw..R/RR.wRRRww.RR/RRRRRRwwRRRR/rr.RRwwRr.rr/r..RwwRrr..r/....wrrr"
                    : "....wwGG/G..wwGGGw..G/GG.wGGGww.GG/GGGGGGwwGGGG/gg.GGwwGg.gg/g..GwwGgg..g/....wggg";
            case PieceIcon.Bed: return "bb.................../bb..www............bb/bb.wwwwsiiiiiiiiiiibb/bb.wwwwsttttsttttttbb/bb.wwwwsttttsttttttbb/bb.sssssttttsttttttbb/bbwwwwwwiiiiiiiiiiibb/bbbbbbbbbbbbbbbbbbbbb/kkkkkkkkkkkkkkkkkkkkk/bk.................bk";
            case PieceIcon.Window: return "bbbbbbbbbbb/bstttbtttsb/bttwtbttttb/bttttbtwttb/bbbbbbbbbbb/bttttbttttb/btwttbttwtb/bssttbstssb/bwwwwbwwwwb/sssssssssss";
            case PieceIcon.Stove: return "...ii/...ii/bbbbbbbb/iiiiiiii/issssssi/isdoRdsi/isRYodsi/issssssi/iiiiiiii/ii....ii";
            case PieceIcon.Train: return "RRRRRRR...YY/.RwwrR....yy/.RssrR..RRRRRR/.RRRrR...rrr/.RRRrRgggggG./.rrrrrGGGGGGb/yyyYYYyyyyyyyy/.ddd....ddd/.dYd....dYd/.ddd....ddd";
            case PieceIcon.Kite: return "....R/...RRR/..RRRRR/.RRRYYYY/RRRRYYYYY/.tttYYYY/..tttYY/...ttt/....t/.....s/....s/...R.R/....R";
            case PieceIcon.Apple: return ".....k.GGGG/.....kGGGG/..RR..k.RR/.RpRRRRRRRR/RpwRRRRRRRRr/RpRRRRRRRRRr/RRRRRRRRRRRr/RRRRRRRRRRrr/.RRRRRRRRrr/..rrr..rrr";
            case PieceIcon.Kennel: return "......R/.....RRR/....RRRRR/...RRrrrRR/..RRbbbbbRR/.RRbbbbbbbRR/RRbbYwYbbbbRR/..bbbbbbbbb/..bbbdddbbb/..bbdddddbb/..bbdddddbb/..kkdddddkk";
            case PieceIcon.Child: return "..RRRRRww/.RRRRRRR/wwwwwwwww/.bpppppb/.bpdpdpb/..ppppp/.ggYYYgg/pgGgygGgp/.gGgygGg/.ggggggg/..kk.kk";
            case PieceIcon.Key: return "..YYY/.YwwwY/Yy...yY/Yy...yYYYYYYYYY/Yy...yYyyyyyyyy/.YyyyY....yy.yy/..yyy.....yy.yy";
            case PieceIcon.Lock: return "...sssss/..siiiis/..si..is/..si..is/yyyyyyyyyy/yYYYYYYYYy/yYYYddYYYy/yYYYddYYYy/yYYddddYYy/yyyyyyyyyy";
            case PieceIcon.Logs: return "....bbbbbbb/..byyyyyyb/Ybkbbbbbby/YbkbbbbbbY/.bbbbbbbb/.kbbbbbbkk/YykbbbbkkY/YykbbbbkkY/.kkkkkkk";
            case PieceIcon.Matches: return ".........R/.........o/..wwwwww.b/.wwwwwwr.b/wwwRRRrr.b/wRYYYYrr.b/wRyyYyrr.b/wRYYYYrr.b/wRRRRRrr.b/sssssss";
            case PieceIcon.Hearth:
            case PieceIcon.Fire:
                return "bbbbbbbbbbbbbb/kkkkkkkkkkkkkk/.rrrRrrrrRrrr/.RrrddddddrrR/" + (icon == PieceIcon.Fire
                    ? ".rrdddoRdddrr/.rrdRoooRodrr/.RrdRoYYoodrR/.rrdoYwYYodrr/"
                    : (parts & 1) != 0
                        ? ".rrddddddddrr/.rrdyddddydrr/.RrdbybbybdrR/.rrddbyybddrr/"
                        : ".rrddddddddrr/.rrddddddddrr/.RrddddddddrR/.rrdddbbdddrr/") + ".rrdbbbbbbdrr/iiiiiiiiiiiiii";
            case PieceIcon.Chair: return "bbbbbbbbb/byyyyyyyb/b.b.b.b.b/b.b.b.b.b/b.b.b.b.b/bbbbbbbbb/bRRRRRRRb/brrrrrrrb/kkkkkkkkk/bb.....bb/bb.....bb";
            case PieceIcon.Table:
            case PieceIcon.Dinner:
                return "bbbbbbbbbbbbbbbbbb/yyybbbbbbbbbbbbyyy/" + (icon == PieceIcon.Dinner
                    ? "wRRRRRRGGGGRRRRRRw/wRwwwRYooooYRwwwRw/wRwswRYbbbbYRwswRw/wRwwwRRYYYYRRwwwRw/wwwwwwwwwwwwwwwwww/"
                    : "bbbkkkkkkkkkkkkbbb/bbbbbbbbbbbbbbbbbb/bbbbyyybbbyyybbbbb/bbbbbbbbbbbbbbbbbb/kkkkkkkkkkkkkkkkkk/") + ".kk............kk";
            case PieceIcon.Garland: return "GG..........GG/GgGG......GGgG/.RggGGRRGGggR/.RR.ggRRgg.RR/.....YYYY/......YY";
            case PieceIcon.BellCar: return ".....YY/....YYYY/...RRRRRRR/..RssRssRR/.RtttRtttRr/RRRRRRRRRRRRR/rRYYYRRRYYYRr/rrrrrrrrrrrrr/..ddd...ddd/..dYd...dYd/..ddd...ddd";
            case PieceIcon.Wagon: return "............bb/...........b/bbbbbbbbbbb/byyyyyyyyyb/bbbbbbbbbbb/kkkkkkkkkkk/.ddd...ddd/.dYd...dYd/.ddd...ddd";
            case PieceIcon.Handbell: return "....bb/....kk/....bb/...YYYY/..YwYYyy/.YYwYYYyy/.YwYYYYyy/.YYYYYYyy/YYYYYYYYyy/yyyyyyyyyy/....yy";
            case PieceIcon.Drawing: return "wwwwwwwwwsss/wwwwwRRwwsww/wwwwRwwRwsss/wwwRwwwwRwww/wwwRwwwwRwww/wwRwwwwwwRww/wwRRRRRRRRww/wwwwwRRwwwww/wwwwwwwwwwww/wiiiiiiwwwww/ssssssssssss";
            case PieceIcon.Fence: return "..ww....ww../.wssw..wssw./..bk....bk../wwwwwwwwwwww/bbybbbbbybbb/kkbkkkkkbkkk/..bk....bk../bbbbbbbbbbbb/kkbkkkkkbkkk/..bk....bk..";
            case PieceIcon.Awning: return ".wwwwwwwwwwwwwwwwwwwwww./.RRRwwwRRRwwwRRRwwwRRR./RRRRwwwRRRwwwRRRwwwRRRR/rRRrwswrRrwswrRrwswrRRr/.rr.ss.rrr.s.rrr.ss.rr./.bk.................bk./.bk.................bk./wwwwwwwwwwwwwwwwwwwwwww/byyyyyyyyyyyyyyyyyyyyyb/kkkkkkkkkkkkkkkkkkkkkkk";
            case PieceIcon.Shop: return "................wwww..../...........ww...brbk..../..........wwww..brbk..../.........wwRRww.brbk..../........wwRRrRwwbrbk..../.......wwRRrrrRwwrbk..../......wwRRrrRrrRwwbk..../.....wwRRrrRrrRrRwwk..../....wwRRrrRrrRrrrRww..../...wwRRrrRrrRrrRrrRww.../..wwRRrrRrrRrrRrrRrRww../.wwwwwwwwwwwwwwwwwwwwww./.ssssssssssssssssssssss./..bGgggRgggYgggRggggGb../..kbkkkkkkkkkkkkkkkkbk../..kbwYwYwbrrrrbwYwYwbk../..kbYYwYYbrRRrbYYwYYbk../..kbwwwwwbrRRrbwwwwwbk../..kbYYwYYbrRYrbYYwYYbk../..kbwwwwwbrRRrbwwwwwbk../..kkkkkkkbrRRrbkkkkkkk../..bbbbbbbbrRrrbbbbbbbb../.wwwwwwwwsssssswwwwwwww.";
            case PieceIcon.BrokenFloor: return "....ss..s.../..sstiiisss./.stidddddits/.tiddddddddi/ssiddddddddi/tiddddddddi./.iddddddddis/.titdddddit./..sstiiits../...s.ss.s...";
            case PieceIcon.SnowPile: return ".....wwww..../....wwwwws.../...wwwwwwss../..wwwswwsssw./.wwwsswwwwwws/.wwwwwwwwwwss/wwwwsswwwssst/ssssssssssttt/.tttttttttti.";
            case PieceIcon.Beam: return ".........bbkk/........bbybk/......bbbybk/....bbbbybk/...bbbbybk/..bbbybbk/.bbybbkk/bbybbkk/bybbkk/bbkk";
            case PieceIcon.Kindness:
            case PieceIcon.Love:
                return icon == PieceIcon.Kindness
                    ? "..wwwwww/.wsswwsst/wsswttssst/ttstwwtttt/.tstwwtti/..ttssti/...tssi/....ti"
                    : ".pRR..RRp/pwwRRRRRRp/RwRRRRRRRr/RRRRRRRRrr/.RRRRRRrr/..RRRRrr/...RRrr/....rr";
            case PieceIcon.Shelf: return "bbbbbbbbbb/bRwtggRRtb/bRwtggRRtb/kkkkkkkkkk/bwwYYgRRib/bggYYgRRib/bbbbbbbbbb";
            case PieceIcon.Threshold: return "bbbggggbbb/bbbgRRgbbb/kkkggggkkk/biiiiiiiib/biiiwwiiib/biiiwwiiib/biiwwwwiib/biwwwwwwib/biiiwwiiib/kkkiiiikkk";
            case PieceIcon.Plate: return "..wwwwww/.wssssssw/wswwwwwwsw/wswwwwwwsw/.wssssssw/..wwwwww";
            case PieceIcon.Arch: return "...bbbbbb/..byyyyyyb/.byy....yyb/byy......yyb/bb........bb/bb........bb/bb........bb/kk........kk";
            case PieceIcon.Stairs: return "........bbb/........kkb/.....bbbbbb/.....kkkkkb/..bbbbbbbbb/..kkkkkkkkb/bbbbbbbbbbb/kkkkkkkkkkk";
            default: throw new System.ArgumentOutOfRangeException(nameof(icon));
        }
    }

    // Bits follow the six Needs slots. All stages share a canvas and baseline.
    static string Snowman(int parts)
    {
        if (parts == 0)
            return "............./............./............./............./............./............./............./"
                + ".....www...../...wwwwwws.../..wwwwwwwss../.wwwwwwwwwss./.wwwwwwwwsss./..wwwwwwsss../...sssssss...";

        bool hat = (parts & 2) != 0;
        bool scarf = (parts & 4) != 0;
        bool nose = (parts & 8) != 0;
        bool upper = (parts & 16) != 0;
        bool lower = (parts & 32) != 0;
        return (hat ? "....ddddd..../....dgggd..../...ddddddd.../" : "............./............./.....www...../")
            + "....wwwws..../...wwdwdws.../"
            + (nose ? "...wwwwoooo../" : "...wwwwwss.../")
            + "....wwwss..../"
            + (scarf ? "...RRRRRRr.../.bwwwwwwRssb./" : "...sssssss.../.bwwwwwwwssb./")
            + "..wwww" + (upper ? "d" : "w") + (scarf ? "wRss../.wwwwwwwRrss./" : "wwss../.wwwwwwwwsss./")
            + (lower ? ".wwwwwdwwsss./" : ".wwwwwwwwsss./")
            + "..wwwwwwsss../...sssssss...";
    }
}
