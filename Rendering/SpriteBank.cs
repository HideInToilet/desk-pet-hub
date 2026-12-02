using System.Windows.Media.Imaging;
using DeskPetHub.Models;

namespace DeskPetHub.Rendering;

/// <summary>
/// Loads all 51 embedded full-body character sprites across all 3 theme packs
/// (Tom &amp; Jerry: 21, Friends lyx/gyn/msy: 15, Harry Potter: 15 — including dedicated hand-drawn Sleep sprites for all 9 characters!)
/// + 12 circular avatar thumbnails.
/// </summary>
public sealed class SpriteBank
{
    public const double WaistBaselineRatio = 438.0 / 512.0;

    private readonly BitmapSource[,] _bitmaps = new BitmapSource[9, 7];
    private readonly Dictionary<string, BitmapSource> _avatars = new();

    public SpriteBank()
    {
        // 1. Tom & Jerry (7 native poses each, including dedicated hand-drawn Sleep sprite)
        var tjChars = new[] { (PetCharacter.Jerry, "tj_jerry"), (PetCharacter.Tom, "tj_tom"), (PetCharacter.Spike, "tj_spike") };
        var tjPoses = new[]
        {
            (CharacterPose.Idle, "idle"),
            (CharacterPose.Left, "left"),
            (CharacterPose.Right, "right"),
            (CharacterPose.Special, "special"),
            (CharacterPose.MouseIdle, "mouse_idle"),
            (CharacterPose.MouseTap, "mouse_tap"),
            (CharacterPose.Sleep, "sleep")
        };
        foreach (var (cid, prefix) in tjChars)
            foreach (var (pose, suffix) in tjPoses)
                _bitmaps[(int)cid, (int)pose] = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_{suffix}.png");

        // 2. Friends & Harry Potter (5 native poses including dedicated hand-drawn Sleep sprite)
        var chibiChars = new[]
        {
            (PetCharacter.Lyx, "fr_lyx"),
            (PetCharacter.Gyn, "fr_gyn"),
            (PetCharacter.Msy, "fr_msy"),
            (PetCharacter.Harry, "hp_harry"),
            (PetCharacter.Hermione, "hp_hermione"),
            (PetCharacter.Draco, "hp_draco")
        };
        foreach (var (cid, prefix) in chibiChars)
        {
            var mi = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_mouse_idle.png");
            var mt = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_mouse_tap.png");
            var kl = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_kb_left.png");
            var sp = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_special.png");
            var sl = LoadPng($"pack://application:,,,/Assets/Sprites/{prefix}_sleep.png");

            _bitmaps[(int)cid, (int)CharacterPose.MouseIdle] = mi;
            _bitmaps[(int)cid, (int)CharacterPose.MouseTap] = mt;
            _bitmaps[(int)cid, (int)CharacterPose.Left] = kl;
            _bitmaps[(int)cid, (int)CharacterPose.Special] = sp;
            _bitmaps[(int)cid, (int)CharacterPose.Idle] = mi;
            _bitmaps[(int)cid, (int)CharacterPose.Right] = mi;
            _bitmaps[(int)cid, (int)CharacterPose.Sleep] = sl;
        }

        // 3. Circular avatars for SettingsWindow
        string[] avatarKeys =
        {
            "tj_jerry", "tj_tom", "tj_spike", "tj_trio",
            "fr_lyx", "fr_gyn", "fr_msy", "fr_trio",
            "hp_harry", "hp_hermione", "hp_draco", "hp_trio"
        };
        foreach (var key in avatarKeys)
            _avatars[key] = LoadPng($"pack://application:,,,/Assets/Avatars/{key}.png");
    }

    public BitmapSource Get(PetCharacter id, CharacterPose pose)
        => _bitmaps[(int)id, (int)pose];

    public BitmapSource GetAvatar(string key)
        => _avatars[key];

    private static BitmapSource LoadPng(string packUri)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(packUri, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
