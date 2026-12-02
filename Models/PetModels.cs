namespace DeskPetHub.Models;

public enum PetTheme
{
    TomAndJerry = 0,  // 猫和老鼠：杰瑞 / 汤姆 / 史派克
    Friends = 1,      // 好友三人：lyx / gyn / msy
    HarryPotter = 2   // 哈利·波特：哈利 / 赫敏 / 德拉科
}

public enum PetSlot
{
    Char1 = 0,
    Char2 = 1,
    Char3 = 2,
    Trio = 3
}

public enum PetCharacter
{
    Jerry = 0,
    Tom = 1,
    Spike = 2,
    Lyx = 3,
    Gyn = 4,
    Msy = 5,
    Harry = 6,
    Hermione = 7,
    Draco = 8
}

public enum CharacterPose
{
    Idle = 0,
    Left = 1,
    Right = 2,
    Special = 3,
    MouseIdle = 4,
    MouseTap = 5,
    Sleep = 6
}

public enum KeySide
{
    Left,
    Right,
    Both
}

public sealed class PetSettings
{
    public PetTheme Theme { get; set; } = PetTheme.HarryPotter;
    public PetSlot Slot { get; set; } = PetSlot.Trio;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 1.0;
    public bool AlwaysOnTop { get; set; } = true;
    public bool ClickThrough { get; set; } = false;
    public bool ShowDeskProps { get; set; } = true;
    public bool ShowTrioEasterEgg { get; set; } = true;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool ShownClickThroughTip { get; set; } = false;
}

public static class PetCatalog
{
    public static (PetCharacter Left, PetCharacter Center, PetCharacter Right) GetTrioOrder(PetTheme theme) => theme switch
    {
        PetTheme.TomAndJerry => (PetCharacter.Tom, PetCharacter.Jerry, PetCharacter.Spike),
        PetTheme.Friends => (PetCharacter.Lyx, PetCharacter.Gyn, PetCharacter.Msy),
        _ => (PetCharacter.Harry, PetCharacter.Hermione, PetCharacter.Draco)
    };

    public static PetCharacter GetSingleCharacter(PetTheme theme, PetSlot slot) => (theme, slot) switch
    {
        (PetTheme.TomAndJerry, PetSlot.Char1) => PetCharacter.Jerry,
        (PetTheme.TomAndJerry, PetSlot.Char2) => PetCharacter.Tom,
        (PetTheme.TomAndJerry, _) => PetCharacter.Spike,

        (PetTheme.Friends, PetSlot.Char1) => PetCharacter.Lyx,
        (PetTheme.Friends, PetSlot.Char2) => PetCharacter.Gyn,
        (PetTheme.Friends, _) => PetCharacter.Msy,

        (PetTheme.HarryPotter, PetSlot.Char1) => PetCharacter.Harry,
        (PetTheme.HarryPotter, PetSlot.Char2) => PetCharacter.Hermione,
        _ => PetCharacter.Draco
    };

    public static string GetDisplayName(PetTheme theme, PetSlot slot) => (theme, slot) switch
    {
        (PetTheme.TomAndJerry, PetSlot.Char1) => "杰瑞",
        (PetTheme.TomAndJerry, PetSlot.Char2) => "汤姆",
        (PetTheme.TomAndJerry, PetSlot.Char3) => "史派克",
        (PetTheme.TomAndJerry, PetSlot.Trio) => "三人同屏",

        (PetTheme.Friends, PetSlot.Char1) => "lyx",
        (PetTheme.Friends, PetSlot.Char2) => "gyn",
        (PetTheme.Friends, PetSlot.Char3) => "msy",
        (PetTheme.Friends, PetSlot.Trio) => "三人同屏",

        (PetTheme.HarryPotter, PetSlot.Char1) => "哈利",
        (PetTheme.HarryPotter, PetSlot.Char2) => "赫敏",
        (PetTheme.HarryPotter, PetSlot.Char3) => "德拉科",
        _ => "三人同屏"
    };

    public static string GetAvatarResourceKey(PetTheme theme, PetSlot slot) => (theme, slot) switch
    {
        (PetTheme.TomAndJerry, PetSlot.Char1) => "tj_jerry",
        (PetTheme.TomAndJerry, PetSlot.Char2) => "tj_tom",
        (PetTheme.TomAndJerry, PetSlot.Char3) => "tj_spike",
        (PetTheme.TomAndJerry, PetSlot.Trio) => "tj_trio",

        (PetTheme.Friends, PetSlot.Char1) => "fr_lyx",
        (PetTheme.Friends, PetSlot.Char2) => "fr_gyn",
        (PetTheme.Friends, PetSlot.Char3) => "fr_msy",
        (PetTheme.Friends, PetSlot.Trio) => "fr_trio",

        (PetTheme.HarryPotter, PetSlot.Char1) => "hp_harry",
        (PetTheme.HarryPotter, PetSlot.Char2) => "hp_hermione",
        (PetTheme.HarryPotter, PetSlot.Char3) => "hp_draco",
        _ => "hp_trio"
    };
}
