using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DeskPetHub.Models;
using DeskPetHub.Services;

namespace DeskPetHub.Rendering;

/// <summary>
/// Unified hardware-accelerated 60 FPS desktop pet renderer supporting all 3 character themes:
/// 1. Tom &amp; Jerry (Jerry / Tom / Spike + slapstick Trio drama + Swiss cheese)
/// 2. Friends (lyx / gyn / msy + Besties V-sign/pout cheer + bubble milk tea)
/// 3. Harry Potter (Harry / Hermione / Draco + Hogwarts wand-sparkle cheer + Golden Snitch)
/// </summary>
public sealed class PetStageControl : FrameworkElement
{
    public const double SingleLogicalWidth = 248.0;
    public const double SingleLogicalHeight = 262.0;
    public const double TrioLogicalWidth = 456.0;
    public const double TrioLogicalHeight = 270.0;

    private readonly SpriteBank _sprites;
    private readonly Random _rng = new();

    // Shared ink & basic brushes
    private static readonly Color InkColor = Color.FromRgb(56, 36, 28);
    private static readonly Brush InkBrush = FreezeBrush(InkColor);
    private static readonly Brush WhiteBrush = FreezeBrush(Colors.White);
    private static readonly Brush ScleraShadowBrush = FreezeBrush(Color.FromArgb(34, 124, 108, 124));
    private static readonly Pen InkPenThick = FreezePen(InkColor, 2.5);
    private static readonly Pen InkPenMed = FreezePen(InkColor, 1.85);
    private static readonly Pen InkPenThin = FreezePen(InkColor, 1.25);

    // Tom & Jerry awake eye palettes (sleeping & blinking use dedicated hand-drawn CharacterPose.Sleep sprites!)
    private static readonly Brush TomScleraBrush = FreezeBrush(Color.FromRgb(218, 226, 62));
    private static readonly Brush TomIrisBrush = FreezeBrush(Color.FromRgb(84, 158, 52));

    // Watercolor Chibi eye palettes (Caramel for Friends/Hermione, Emerald for Harry, Silver-Ice for Draco!)
    private static readonly Brush CaramelIrisGrad = CreateVerticalGradient(
        (0.0, Color.FromRgb(42, 24, 16)), (0.46, Color.FromRgb(64, 38, 26)),
        (0.78, Color.FromRgb(142, 92, 56)), (1.0, Color.FromRgb(198, 146, 98)));
    private static readonly Brush CaramelGlowBrush = FreezeBrush(Color.FromArgb(145, 218, 164, 106));

    private static readonly Brush EmeraldIrisGrad = CreateVerticalGradient(
        (0.0, Color.FromRgb(18, 56, 28)), (0.45, Color.FromRgb(30, 102, 46)),
        (0.78, Color.FromRgb(64, 164, 78)), (1.0, Color.FromRgb(130, 216, 118)));
    private static readonly Brush EmeraldGlowBrush = FreezeBrush(Color.FromArgb(145, 148, 232, 134));

    private static readonly Brush DracoIrisGrad = CreateVerticalGradient(
        (0.0, Color.FromRgb(40, 48, 58)), (0.46, Color.FromRgb(74, 88, 104)),
        (0.78, Color.FromRgb(136, 158, 178)), (1.0, Color.FromRgb(192, 212, 228)));
    private static readonly Brush DracoGlowBrush = FreezeBrush(Color.FromArgb(145, 206, 226, 244));

    private static readonly Pen ChibiIrisRimPen = FreezePen(Color.FromRgb(48, 28, 20), 1.1);
    private static readonly Brush ChibiPupilBrush = FreezeBrush(Color.FromRgb(28, 16, 12));

    // Desk & device brushes
    private static readonly Brush ShadowBrush = FreezeBrush(Color.FromArgb(54, 40, 24, 18));
    private static readonly Brush DeskTopBrush = FreezeBrush(Color.FromRgb(234, 188, 134));
    private static readonly Brush DeskHighlightBrush = FreezeBrush(Color.FromRgb(252, 226, 186));
    private static readonly Brush DeskFrontBrush = FreezeBrush(Color.FromRgb(186, 126, 74));
    private static readonly Brush DeskRimBrush = FreezeBrush(Color.FromRgb(146, 92, 48));

    private static readonly Brush KbBaseBrush = FreezeBrush(Color.FromRgb(86, 70, 64));
    private static readonly Brush KbPlateBrush = FreezeBrush(Color.FromRgb(62, 50, 46));
    private static readonly Brush KeyCapIdleBrush = FreezeBrush(Color.FromRgb(255, 249, 240));
    private static readonly Brush KeyCapSideBrush = FreezeBrush(Color.FromRgb(220, 200, 180));
    private static readonly Brush KeyCapActiveTj = FreezeBrush(Color.FromRgb(255, 214, 68));
    private static readonly Brush KeyCapHeavyTj = FreezeBrush(Color.FromRgb(255, 136, 46));
    private static readonly Brush KeyCapActiveFr = FreezeBrush(Color.FromRgb(255, 184, 204));
    private static readonly Brush KeyCapHeavyFr = FreezeBrush(Color.FromRgb(255, 130, 160));
    private static readonly Brush KeyCapActiveHp = FreezeBrush(Color.FromRgb(252, 208, 92));
    private static readonly Brush KeyCapHeavyHp = FreezeBrush(Color.FromRgb(118, 212, 136));

    private static readonly Brush PadTjBrush = FreezeBrush(Color.FromRgb(252, 206, 82));
    private static readonly Brush PadTjInner = FreezeBrush(Color.FromRgb(244, 184, 52));
    private static readonly Brush PadFrBrush = FreezeBrush(Color.FromRgb(255, 218, 158));
    private static readonly Brush PadFrInner = FreezeBrush(Color.FromRgb(252, 200, 126));
    private static readonly Brush PadHpBrush = FreezeBrush(Color.FromRgb(232, 200, 128));
    private static readonly Brush PadHpInner = FreezeBrush(Color.FromRgb(214, 178, 102));

    private static readonly Brush MouseBodyBrush = FreezeBrush(Color.FromRgb(255, 251, 246));
    private static readonly Brush MouseLeftActiveBrush = FreezeBrush(Color.FromRgb(255, 156, 172));
    private static readonly Brush MouseRightActiveBrush = FreezeBrush(Color.FromRgb(118, 194, 255));
    private static readonly Brush MouseWheelBrush = FreezeBrush(Color.FromRgb(92, 74, 68));

    // Theme-specific Trio desk props
    private static readonly Brush CheeseTopBrush = FreezeBrush(Color.FromRgb(255, 214, 62));
    private static readonly Brush CheeseSideBrush = FreezeBrush(Color.FromRgb(236, 174, 28));
    private static readonly Brush CheeseHoleBrush = FreezeBrush(Color.FromRgb(196, 132, 16));

    private static readonly Brush CupBodyBrush = FreezeBrush(Color.FromRgb(244, 210, 174));
    private static readonly Brush CupLidBrush = FreezeBrush(Color.FromRgb(255, 249, 244));
    private static readonly Brush StrawBrush = FreezeBrush(Color.FromRgb(250, 132, 154));
    private static readonly Brush PearlBrush = FreezeBrush(Color.FromRgb(78, 50, 38));

    private static readonly Brush SnitchGoldBrush = FreezeBrush(Color.FromRgb(255, 206, 68));
    private static readonly Brush SnitchShineBrush = FreezeBrush(Color.FromRgb(255, 244, 182));
    private static readonly Brush SnitchWingBrush = FreezeBrush(Color.FromRgb(244, 248, 255));

    // Particles & comic callouts
    private static readonly Brush BurstYellowBrush = FreezeBrush(Color.FromRgb(255, 226, 64));
    private static readonly Brush BurstRedBrush = FreezeBrush(Color.FromRgb(234, 64, 52));
    private static readonly Brush BurstGoldTextBrush = FreezeBrush(Color.FromRgb(186, 86, 20));
    private static readonly Brush SweatBlueBrush = FreezeBrush(Color.FromRgb(118, 212, 255));
    private static readonly Brush SleepBubbleBrush = FreezeBrush(Color.FromRgb(248, 252, 255));
    private static readonly Brush DarkTextBrush = FreezeBrush(Color.FromRgb(56, 34, 26));
    private static readonly Typeface ComicTypeface = new(new FontFamily("Segoe UI Black, Arial Black, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);

    // Current Theme & Slot
    public PetTheme Theme { get; private set; } = PetTheme.HarryPotter;
    public PetSlot Slot { get; private set; } = PetSlot.Trio;
    public bool ShowDeskProps { get; set; } = true;
    public bool ShowTrioEasterEgg { get; set; } = true;

    private double _windowScreenLeft = 1200;
    private double _windowScreenTop = 760;
    private double _windowScale = 1.0;

    private double _elapsed;
    private double _idleSeconds;
    private bool _isSleeping;
    private double _cursorScreenX = 960;
    private double _cursorScreenY = 540;
    private double _targetMouseX = 0.5;
    private double _targetMouseY = 0.5;
    private double _smoothMouseX = 0.5;
    private double _smoothMouseY = 0.5;
    private double _lastMouseActiveTime = 0.0;
    private double _lastKeyPressTime = -10.0;

    private bool _leftMouseDown;
    private bool _rightMouseDown;
    private double _leftClickFlash;
    private double _rightClickFlash;
    private double _wheelFlash;

    private readonly double[,] _keyGlow = new double[4, 8];
    private readonly bool[,] _keyHeavyGlow = new bool[4, 8];

    private readonly Queue<double> _recentKeyTimes = new();
    private double _currentKps;
    private bool _lastPawWasLeft;
    private int _lastKeyCol = 3;
    private double _deskShake;

    private sealed class CharState
    {
        public CharacterPose Pose = CharacterPose.MouseIdle;
        public double PoseTimer;
        public double TapBounceTimer;
        public double PendingTapDuration;
        public double PendingTapSquash;
        public double PendingTapTilt;
        public double Squash;
        public double TiltDeg;
        public double OffsetX;
        public double Vibrate;
        public double PhaseOffset;

        public double LookX;
        public double LookY;
        public bool IsBlinking;
        public double BlinkHoldTimer;
        public double NextBlinkIn = 3.0;

        public Rect LastHitRect;
    }

    // 3 active character slots (index 0=Left/Char1, 1=Center/Char2, 2=Right/Char3)
    private readonly CharState[] _states = new CharState[9];

    // Tom & Jerry Drama state
    private enum TjDramaPhase { Normal, TomLunge, SpikeBark, TomPanic, Cooldown }
    private TjDramaPhase _tjDrama = TjDramaPhase.Normal;
    private double _tjDramaTimer;
    private double _tomSneakProgress;

    // Friends / Harry Potter Trio Cheer state
    private double _cheerEnergy;
    private double _cheerTimer;

    private double _calloutTimer;
    private string _calloutText = "GRRR!!";
    private bool _calloutIsMagic;

    private enum ParticleKind { Spark, Star, Heart, Zzz, Sweat, Exclaim, Cheese }

    private sealed class StageParticle
    {
        public ParticleKind Kind;
        public double X, Y, Vx, Vy;
        public double Age, Lifetime;
        public double Size, Rotation, RotSpeed;
        public Color Color;
    }

    private readonly List<StageParticle> _particles = new();
    private double _zzzSpawnTimer;
    private bool _isPreviewFrozen;

    public PetStageControl(SpriteBank sprites)
    {
        _sprites = sprites;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        SnapsToDevicePixels = false;
        IsHitTestVisible = true;

        for (int i = 0; i < 9; i++)
            _states[i] = new CharState { PhaseOffset = i * 1.4, NextBlinkIn = 2.1 + (i % 3) * 1.1 };

        ResetAllPoses();
    }

    public double LogicalWidth => Slot == PetSlot.Trio ? TrioLogicalWidth : SingleLogicalWidth;
    public double LogicalHeight => Slot == PetSlot.Trio ? TrioLogicalHeight : SingleLogicalHeight;

    public void UpdateWindowScreenBounds(double left, double top, double scale)
    {
        _windowScreenLeft = left;
        _windowScreenTop = top;
        _windowScale = Math.Max(0.25, scale);
    }

    public void SetSelection(PetTheme theme, PetSlot slot)
    {
        bool sizeChanged = (Slot == PetSlot.Trio) != (slot == PetSlot.Trio);
        if (Theme == theme && Slot == slot) return;

        Theme = theme;
        Slot = slot;
        _tjDrama = TjDramaPhase.Normal;
        _tjDramaTimer = 0;
        _tomSneakProgress = 0;
        _cheerTimer = 0;
        _cheerEnergy = 0;
        _calloutTimer = 0;
        _particles.Clear();
        ResetAllPoses();

        if (sizeChanged) InvalidateMeasure();
        InvalidateVisual();
    }

    private CharacterPose GetRestPose(PetCharacter id)
    {
        if (Slot == PetSlot.Trio)
        {
            if (Theme == PetTheme.TomAndJerry)
                return id == PetCharacter.Spike ? CharacterPose.MouseIdle : CharacterPose.Idle;
            return CharacterPose.MouseIdle;
        }
        return ShowDeskProps ? CharacterPose.MouseIdle : CharacterPose.Idle;
    }

    private void ResetAllPoses()
    {
        for (int i = 0; i < 9; i++)
        {
            var c = _states[i];
            c.Pose = GetRestPose((PetCharacter)i);
            c.PoseTimer = 0;
            c.TapBounceTimer = 0;
            c.PendingTapDuration = 0;
            c.PendingTapSquash = 0;
            c.PendingTapTilt = 0;
            c.Squash = 0;
            c.TiltDeg = 0;
            c.OffsetX = 0;
            c.Vibrate = 0;
            c.IsBlinking = false;
            c.BlinkHoldTimer = 0;
        }
    }

    public void OnKeyEvent(KeyActivityEvent e)
    {
        if (_isPreviewFrozen || !e.IsDown) return;

        bool wasSleeping = _isSleeping;
        _idleSeconds = 0;
        _isSleeping = false;
        _lastKeyPressTime = _elapsed;

        int r = Math.Clamp(e.Row, 0, 3);
        int c = Math.Clamp((e.Col * 8) / 10, 0, 7);
        _lastKeyCol = c;
        _keyGlow[r, c] = 1.0;
        _keyHeavyGlow[r, c] = e.IsHeavy;

        _recentKeyTimes.Enqueue(_elapsed);
        while (_recentKeyTimes.Count > 0 && _elapsed - _recentKeyTimes.Peek() > 1.2)
            _recentKeyTimes.Dequeue();
        _currentKps = _recentKeyTimes.Count / 1.2;

        if (wasSleeping)
            SpawnParticle(ParticleKind.Exclaim, LogicalWidth * 0.5, 38, 0, -24, 0.8, 20, Color.FromRgb(255, 110, 86));

        if (Slot == PetSlot.Trio)
            HandleTrioKeyPress(e, _currentKps);
        else
            HandleSingleKeyPress(PetCatalog.GetSingleCharacter(Theme, Slot), e, _currentKps);

        var kbRect = GetKeyboardRect();
        double keyX = kbRect.Left + (c + 0.5) / 8.0 * kbRect.Width;
        double keyY = kbRect.Top + (r + 0.3) / 4.0 * kbRect.Height;
        SpawnTypingSparks(keyX, keyY, e.IsHeavy || _currentKps > 6.5 ? 3 : 2, e.IsHeavy);

        if (e.IsHeavy)
            _deskShake = Math.Min(3.2, _deskShake + 1.8);
    }

    private void HandleSingleKeyPress(PetCharacter id, KeyActivityEvent e, double kps)
    {
        var cs = _states[(int)id];

        // ALWAYS tap the keyboard with the keyboard-side hand (MouseTap) for EVERY key
        // while keeping the mouse-side hand steadily resting on & gliding with the mouse!
        double tapDur = e.IsHeavy ? 0.135 : 0.105;
        double squash = e.IsHeavy ? 0.105 : 0.070;
        double tilt = e.IsHeavy ? -2.8 : (e.Side == KeySide.Left ? -2.4 : -1.6);

        if (cs.Pose == CharacterPose.MouseTap && cs.TapBounceTimer <= 0)
        {
            cs.Pose = CharacterPose.MouseIdle;
            cs.PoseTimer = 0;
            cs.TapBounceTimer = 0.036;
            cs.PendingTapDuration = tapDur;
            cs.PendingTapSquash = squash;
            cs.PendingTapTilt = tilt;
        }
        else if (cs.TapBounceTimer > 0)
        {
            cs.PendingTapDuration = Math.Max(cs.PendingTapDuration, tapDur);
            cs.PendingTapSquash = Math.Max(cs.PendingTapSquash, squash);
            cs.PendingTapTilt = tilt;
        }
        else
        {
            cs.Pose = CharacterPose.MouseTap;
            cs.PoseTimer = tapDur;
            cs.Squash = squash;
            cs.TiltDeg = tilt;
        }

        if (kps > 7.5 && _rng.NextDouble() < 0.28)
        {
            var pKind = Theme == PetTheme.TomAndJerry ? ParticleKind.Sweat : (Theme == PetTheme.Friends ? ParticleKind.Heart : ParticleKind.Star);
            var col = Theme == PetTheme.TomAndJerry ? Color.FromRgb(118, 212, 255) : (Theme == PetTheme.Friends ? Color.FromRgb(255, 118, 152) : Color.FromRgb(255, 216, 76));
            SpawnParticle(pKind, LogicalWidth * 0.5 + (_rng.NextDouble() - 0.5) * 84, 56,
                (_rng.NextDouble() - 0.5) * 32, -34, 0.80, 9.5, col);
        }
    }

    private void HandleTrioKeyPress(KeyActivityEvent e, double kps)
    {
        if (Theme == PetTheme.TomAndJerry)
        {
            HandleTomJerryTrioKey(e, kps);
            return;
        }

        if (_cheerTimer > 0) return;

        var (leftId, centerId, rightId) = PetCatalog.GetTrioOrder(Theme);
        var leftC = _states[(int)leftId];
        var midC = _states[(int)centerId];
        var rightC = _states[(int)rightId];

        if (e.IsHeavy)
        {
            midC.Pose = CharacterPose.MouseTap;
            midC.PoseTimer = 0.16;
            midC.Squash = 0.09;
            midC.TiltDeg = 0;
        }
        else if (e.Side == KeySide.Left || (e.Side == KeySide.Both && !_lastPawWasLeft))
        {
            midC.Pose = CharacterPose.Left;
            midC.PoseTimer = 0.14;
            midC.Squash = 0.065;
            midC.TiltDeg = -2.6;
            _lastPawWasLeft = true;
        }
        else
        {
            midC.Pose = midC.Pose == CharacterPose.MouseTap ? CharacterPose.MouseIdle : CharacterPose.MouseTap;
            midC.PoseTimer = 0.14;
            midC.Squash = 0.065;
            midC.TiltDeg = 2.4;
            _lastPawWasLeft = false;
        }

        if (e.Side == KeySide.Left || e.IsHeavy)
        {
            leftC.Pose = e.IsHeavy ? CharacterPose.Left : CharacterPose.MouseTap;
            leftC.PoseTimer = 0.17;
            leftC.Squash = 0.055;
            leftC.TiltDeg = -1.8;
        }

        if (e.IsHeavy)
        {
            rightC.Pose = CharacterPose.MouseTap;
            rightC.PoseTimer = 0.18;
            rightC.Squash = 0.06;
        }

        if (ShowTrioEasterEgg)
        {
            _cheerEnergy = Math.Min(1.0, _cheerEnergy + (e.IsHeavy ? 0.085 : 0.025));
            if (_cheerEnergy >= 1.0 && kps > 5.0)
                TriggerEasterEgg();
        }
    }

    private void HandleTomJerryTrioKey(KeyActivityEvent e, double kps)
    {
        var jerry = _states[(int)PetCharacter.Jerry];
        var tom = _states[(int)PetCharacter.Tom];
        var spike = _states[(int)PetCharacter.Spike];

        if (_tjDrama != TjDramaPhase.TomPanic)
        {
            CharacterPose tap = e.Side == KeySide.Left ? CharacterPose.Left : (e.Side == KeySide.Right ? CharacterPose.Right : (_lastPawWasLeft ? CharacterPose.Right : CharacterPose.Left));
            _lastPawWasLeft = tap == CharacterPose.Left;
            bool giggle = e.IsHeavy && kps > 7.5;
            jerry.Pose = giggle ? CharacterPose.Special : tap;
            jerry.PoseTimer = giggle ? 0.30 : 0.16;
            jerry.Squash = e.IsHeavy ? 0.11 : 0.075;
            jerry.TiltDeg = jerry.Pose == CharacterPose.Left ? -3.6 : 3.6;
        }

        if (ShowTrioEasterEgg && _tjDrama == TjDramaPhase.Normal)
        {
            _tomSneakProgress = Math.Min(1.0, _tomSneakProgress + (e.IsHeavy ? 0.095 : 0.032));
            if (e.Side == KeySide.Left || _rng.NextDouble() < 0.30)
            {
                tom.Pose = _tomSneakProgress > 0.65 ? CharacterPose.Right : CharacterPose.Left;
                tom.PoseTimer = 0.20;
                tom.Squash = 0.055;
            }
            if (e.IsHeavy)
            {
                spike.Pose = CharacterPose.MouseTap;
                spike.PoseTimer = 0.20;
                spike.Squash = 0.07;
            }
            if (_tomSneakProgress >= 1.0 || (e.VkCode == 0x0D && _tomSneakProgress > 0.55 && kps > 5.0))
                TriggerEasterEgg();
        }
    }

    public void TriggerEasterEgg()
    {
        _idleSeconds = 0;
        _isSleeping = false;

        if (Slot != PetSlot.Trio)
        {
            var id = PetCatalog.GetSingleCharacter(Theme, Slot);
            TriggerSinglePoke(id);
            return;
        }

        if (Theme == PetTheme.TomAndJerry)
        {
            _tjDrama = TjDramaPhase.TomLunge;
            _tjDramaTimer = 0;
            _tomSneakProgress = 1.0;
            var tom = _states[(int)PetCharacter.Tom];
            tom.Pose = CharacterPose.Right;
            tom.PoseTimer = 0.45;
            tom.Squash = 0.11;
            tom.TiltDeg = 4.0;
            return;
        }

        _cheerTimer = 1.5;
        _cheerEnergy = 0;
        var (l, c, r) = PetCatalog.GetTrioOrder(Theme);
        foreach (var id in new[] { l, c, r })
        {
            var st = _states[(int)id];
            st.TapBounceTimer = 0;
            st.Pose = CharacterPose.Special;
            st.PoseTimer = 1.5;
            st.Squash = -0.08;
        }

        if (Theme == PetTheme.HarryPotter)
        {
            _calloutText = _rng.NextDouble() < 0.5 ? "LUMOS!" : "MAGIC!";
            _calloutIsMagic = true;
            _calloutTimer = 1.35;
            SpawnParticle(ParticleKind.Star, 78, 44, -14, -26, 1.3, 12.0, Color.FromRgb(255, 218, 68));
            SpawnParticle(ParticleKind.Star, 198, 34, 0, -30, 1.3, 13.0, Color.FromRgb(255, 232, 108));
            SpawnParticle(ParticleKind.Star, 356, 44, 14, -26, 1.3, 12.0, Color.FromRgb(92, 224, 132));
            SpawnParticle(ParticleKind.Spark, 140, 62, -16, -24, 1.0, 8.5, Color.FromRgb(255, 206, 84));
            SpawnParticle(ParticleKind.Spark, 286, 58, 16, -24, 1.0, 8.5, Color.FromRgb(108, 234, 152));
        }
        else
        {
            SpawnParticle(ParticleKind.Heart, 76, 44, -12, -26, 1.25, 11.5, Color.FromRgb(255, 110, 146));
            SpawnParticle(ParticleKind.Star, 198, 34, 0, -30, 1.25, 12.0, Color.FromRgb(255, 214, 72));
            SpawnParticle(ParticleKind.Heart, 358, 44, 12, -26, 1.25, 11.5, Color.FromRgb(255, 134, 168));
        }
    }

    public void OnMouseEvent(MouseActivityEvent e)
    {
        if (_isPreviewFrozen) return;

        bool moved = Math.Abs(e.ScreenX - _cursorScreenX) > 1.5 || Math.Abs(e.ScreenY - _cursorScreenY) > 1.5;
        _cursorScreenX = e.ScreenX;
        _cursorScreenY = e.ScreenY;
        _targetMouseX = e.NormX;
        _targetMouseY = e.NormY;
        _leftMouseDown = e.LeftDown;
        _rightMouseDown = e.RightDown;

        if (moved || e.IsClickEvent || e.IsWheel)
        {
            _lastMouseActiveTime = _elapsed;
            if (Slot != PetSlot.Trio && ShowDeskProps)
            {
                var cs = _states[(int)PetCatalog.GetSingleCharacter(Theme, Slot)];
                if (cs.Pose != CharacterPose.Special && cs.Pose != CharacterPose.MouseTap)
                    cs.Pose = CharacterPose.MouseIdle;
            }
        }

        if (e.IsClickEvent || e.IsWheel)
        {
            _idleSeconds = 0;
            _isSleeping = false;
        }

        if (e.IsClickEvent)
        {
            if (e.IsLeftButton) _leftClickFlash = 1.0;
            else _rightClickFlash = 1.0;

            var holder = Slot == PetSlot.Trio ? PetCatalog.GetTrioOrder(Theme).Right : PetCatalog.GetSingleCharacter(Theme, Slot);
            var cs = _states[(int)holder];
            if (_tjDrama == TjDramaPhase.Normal && _cheerTimer <= 0)
            {
                if (cs.Pose != CharacterPose.MouseTap && cs.Pose != CharacterPose.Special)
                    cs.Pose = CharacterPose.MouseIdle;
                cs.Squash = Math.Max(cs.Squash, 0.055);
                cs.TiltDeg = e.IsLeftButton ? 2.0 : -1.4;
            }
        }

        if (e.IsWheel)
            _wheelFlash = 1.0;
    }

    public void PokeAt(Point localPt)
    {
        _idleSeconds = 0;
        _isSleeping = false;

        var hit = HitTestCharacter(localPt);
        if (hit == null) return;

        if (Slot == PetSlot.Trio && ShowTrioEasterEgg)
        {
            if (Theme != PetTheme.TomAndJerry || hit.Value is PetCharacter.Tom or PetCharacter.Spike)
            {
                TriggerEasterEgg();
                return;
            }
        }

        TriggerSinglePoke(hit.Value);
    }

    private void TriggerSinglePoke(PetCharacter id)
    {
        var cs = _states[(int)id];
        double cx = cs.LastHitRect.Width > 0 ? cs.LastHitRect.Left + cs.LastHitRect.Width * 0.5 : LogicalWidth * 0.5;
        double cy = cs.LastHitRect.Height > 0 ? cs.LastHitRect.Top + 28 : 42;

        cs.TapBounceTimer = 0;
        cs.Pose = CharacterPose.Special;
        cs.PoseTimer = 1.05;
        cs.Squash = -0.095;

        if (id == PetCharacter.Jerry)
        {
            SpawnParticle(ParticleKind.Cheese, cx, cy, (_rng.NextDouble() - 0.5) * 28, -40, 1.1, 18, Color.FromRgb(255, 212, 56));
            SpawnParticle(ParticleKind.Star, cx - 24, cy + 8, -22, -30, 0.85, 11, Color.FromRgb(255, 224, 70));
        }
        else if (id == PetCharacter.Tom)
        {
            cs.Vibrate = 0.45;
            SpawnParticle(ParticleKind.Exclaim, cx, cy - 6, 0, -28, 0.85, 20, Color.FromRgb(242, 64, 52));
            SpawnParticle(ParticleKind.Sweat, cx - 30, cy + 12, -26, -24, 0.75, 10, Color.FromRgb(118, 212, 255));
        }
        else if (id == PetCharacter.Spike)
        {
            _deskShake = 4.0;
            _calloutText = "WOOF!!";
            _calloutIsMagic = false;
            _calloutTimer = 0.85;
            SpawnTypingSparks(cx, cy + 36, 5, true);
        }
        else if (id is PetCharacter.Harry or PetCharacter.Hermione or PetCharacter.Draco)
        {
            var starCol = id == PetCharacter.Draco ? Color.FromRgb(92, 226, 136) : Color.FromRgb(255, 218, 72);
            SpawnParticle(ParticleKind.Star, cx, cy, (_rng.NextDouble() - 0.5) * 16, -34, 1.15, 12.5, starCol);
            SpawnParticle(ParticleKind.Spark, cx - 26, cy + 10, -22, -26, 0.9, 9.0, Color.FromRgb(255, 238, 122));
            SpawnParticle(ParticleKind.Spark, cx + 26, cy + 10, 22, -26, 0.9, 9.0, starCol);
        }
        else
        {
            SpawnParticle(ParticleKind.Heart, cx, cy, (_rng.NextDouble() - 0.5) * 16, -34, 1.15, 11.5, Color.FromRgb(255, 112, 148));
            SpawnParticle(ParticleKind.Star, cx - 26, cy + 10, -22, -28, 0.9, 9.5, Color.FromRgb(255, 216, 76));
            SpawnParticle(ParticleKind.Star, cx + 26, cy + 10, 22, -28, 0.9, 9.5, Color.FromRgb(255, 152, 178));
        }
    }

    private PetCharacter? HitTestCharacter(Point localPt)
    {
        if (Slot != PetSlot.Trio)
        {
            var id = PetCatalog.GetSingleCharacter(Theme, Slot);
            return _states[(int)id].LastHitRect.Contains(localPt) ? id : null;
        }

        var (l, c, r) = PetCatalog.GetTrioOrder(Theme);
        if (_states[(int)c].LastHitRect.Contains(localPt)) return c;
        if (_states[(int)l].LastHitRect.Contains(localPt)) return l;
        if (_states[(int)r].LastHitRect.Contains(localPt)) return r;
        return null;
    }

    public void Tick(double dt)
    {
        if (_isPreviewFrozen) return;

        dt = Math.Clamp(dt, 0.001, 0.05);
        _elapsed += dt;
        _idleSeconds += dt;

        while (_recentKeyTimes.Count > 0 && _elapsed - _recentKeyTimes.Peek() > 1.2)
            _recentKeyTimes.Dequeue();
        _currentKps = _recentKeyTimes.Count / 1.2;

        double mouseLerp = 1.0 - Math.Exp(-26.0 * dt);
        _smoothMouseX += (_targetMouseX - _smoothMouseX) * mouseLerp;
        _smoothMouseY += (_targetMouseY - _smoothMouseY) * mouseLerp;

        _leftClickFlash = Math.Max(0, _leftClickFlash - dt * 5.0);
        _rightClickFlash = Math.Max(0, _rightClickFlash - dt * 5.0);
        _wheelFlash = Math.Max(0, _wheelFlash - dt * 4.5);
        _deskShake = Math.Max(0, _deskShake - dt * 18.0);
        _calloutTimer = Math.Max(0, _calloutTimer - dt);

        if (_cheerTimer > 0)
            _cheerTimer = Math.Max(0, _cheerTimer - dt);
        else if (_idleSeconds > 4.0)
            _cheerEnergy = Math.Max(0, _cheerEnergy - dt * 0.14);

        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 8; c++)
                if (_keyGlow[r, c] > 0)
                    _keyGlow[r, c] = Math.Max(0, _keyGlow[r, c] - dt * 6.5);

        if (_idleSeconds >= 45.0 && _tjDrama == TjDramaPhase.Normal && _cheerTimer <= 0)
        {
            _isSleeping = true;
            _zzzSpawnTimer -= dt;
            if (_zzzSpawnTimer <= 0)
            {
                _zzzSpawnTimer = 1.4;
                double zx = Slot == PetSlot.Trio ? 270 : 186;
                SpawnParticle(ParticleKind.Zzz, zx, 52, 14, -20, 2.0, 14, Colors.White);
            }
        }

        if (Theme == PetTheme.TomAndJerry && Slot == PetSlot.Trio)
        {
            if (_tjDrama != TjDramaPhase.Normal)
                UpdateTjDrama(dt);
            else if (_idleSeconds > 4.0)
                _tomSneakProgress = Math.Max(0, _tomSneakProgress - dt * 0.14);
        }

        foreach (var id in GetVisibleCharacters())
        {
            var cs = _states[(int)id];
            bool lockedInEvent = _tjDrama != TjDramaPhase.Normal || _cheerTimer > 0;

            if (cs.TapBounceTimer > 0)
            {
                cs.TapBounceTimer -= dt;
                if (cs.TapBounceTimer <= 0 && !lockedInEvent)
                {
                    cs.TapBounceTimer = 0;
                    cs.Pose = CharacterPose.MouseTap;
                    cs.PoseTimer = cs.PendingTapDuration > 0 ? cs.PendingTapDuration : 0.105;
                    cs.Squash = cs.PendingTapSquash > 0 ? cs.PendingTapSquash : 0.07;
                    cs.TiltDeg = cs.PendingTapTilt;
                }
            }
            else if (cs.PoseTimer > 0)
            {
                cs.PoseTimer -= dt;
                if (cs.PoseTimer <= 0 && !lockedInEvent)
                    cs.Pose = GetRestPose(id);
            }

            cs.Squash *= Math.Exp(-14.0 * dt);
            cs.TiltDeg *= Math.Exp(-11.0 * dt);
            cs.Vibrate = Math.Max(0, cs.Vibrate - dt);

            UpdateBlink(id, cs, dt, lockedInEvent);
            UpdateEyeTracking(id, cs, dt);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Rotation += p.RotSpeed * dt;
            if (p.Kind is ParticleKind.Spark or ParticleKind.Sweat)
                p.Vy += 100.0 * dt;
        }

        InvalidateVisual();
    }

    private IEnumerable<PetCharacter> GetVisibleCharacters()
    {
        if (Slot != PetSlot.Trio)
        {
            yield return PetCatalog.GetSingleCharacter(Theme, Slot);
            yield break;
        }
        var (l, c, r) = PetCatalog.GetTrioOrder(Theme);
        yield return l;
        yield return c;
        yield return r;
    }

    private void UpdateTjDrama(double dt)
    {
        _tjDramaTimer += dt;
        var jerry = _states[(int)PetCharacter.Jerry];
        var tom = _states[(int)PetCharacter.Tom];
        var spike = _states[(int)PetCharacter.Spike];

        switch (_tjDrama)
        {
            case TjDramaPhase.TomLunge:
                tom.Pose = CharacterPose.Right;
                tom.OffsetX = 32.0 * Math.Min(1.0, _tjDramaTimer / 0.25);
                tom.TiltDeg = 4.0;
                if (_tjDramaTimer >= 0.30)
                {
                    _tjDrama = TjDramaPhase.SpikeBark;
                    _tjDramaTimer = 0;
                    spike.Pose = CharacterPose.Special;
                    spike.Vibrate = 0.95;
                    spike.OffsetX = -14;
                    spike.Squash = -0.07;
                    spike.TiltDeg = -2.5;
                    _deskShake = 4.5;
                    _calloutText = _rng.NextDouble() < 0.5 ? "GRRR!!" : "WOOF!!";
                    _calloutIsMagic = false;
                    _calloutTimer = 1.05;
                    SpawnTypingSparks(355, 114, 6, true);
                }
                break;

            case TjDramaPhase.SpikeBark:
                spike.Pose = CharacterPose.Special;
                spike.OffsetX = -16;
                if (_tjDramaTimer >= 0.16)
                {
                    _tjDrama = TjDramaPhase.TomPanic;
                    _tjDramaTimer = 0;
                    tom.Pose = CharacterPose.Special;
                    tom.Squash = -0.13;
                    tom.Vibrate = 0.85;
                    tom.TiltDeg = -3.0;
                    jerry.Pose = CharacterPose.Special;
                    jerry.Squash = -0.06;
                    SpawnParticle(ParticleKind.Star, 76, 50, -22, -26, 1.15, 14, Color.FromRgb(255, 224, 58));
                    SpawnParticle(ParticleKind.Sweat, 64, 88, -32, -24, 0.85, 10, Color.FromRgb(118, 212, 255));
                }
                break;

            case TjDramaPhase.TomPanic:
                spike.Pose = _tjDramaTimer < 0.85 ? CharacterPose.Special : CharacterPose.MouseIdle;
                spike.OffsetX = _tjDramaTimer < 0.85 ? -14 : -14 * Math.Max(0, 1.0 - (_tjDramaTimer - 0.85) / 0.45);
                tom.Pose = CharacterPose.Special;
                tom.OffsetX = -14.0 * Math.Min(1.0, _tjDramaTimer / 0.20);
                tom.Squash = -0.10 * Math.Exp(-_tjDramaTimer * 1.4);
                jerry.Pose = CharacterPose.Special;
                jerry.Squash = -Math.Abs(Math.Sin(_tjDramaTimer * 14.0)) * 0.065;
                if (_tjDramaTimer >= 1.35)
                {
                    _tjDrama = TjDramaPhase.Cooldown;
                    _tjDramaTimer = 0;
                    _tomSneakProgress = 0;
                }
                break;

            case TjDramaPhase.Cooldown:
                double t = Math.Min(1.0, _tjDramaTimer / 0.45);
                tom.OffsetX *= (1.0 - t * 0.25);
                spike.OffsetX *= (1.0 - t * 0.25);
                if (_tjDramaTimer >= 0.45)
                {
                    _tjDrama = TjDramaPhase.Normal;
                    _tjDramaTimer = 0;
                    ResetAllPoses();
                }
                break;
        }
    }

    private void UpdateBlink(PetCharacter id, CharState cs, double dt, bool lockedInEvent)
    {
        if (_isSleeping || lockedInEvent || cs.Pose != GetRestPose(id) || cs.PoseTimer > 0)
        {
            cs.IsBlinking = false;
            cs.BlinkHoldTimer = 0;
            return;
        }

        // Native hand-drawn cel-animation blink using the dedicated Sleep sprite (zero procedural eyelid overlay!).
        // Gyn & Harry have open-mouth laughs while awake and closed sleepy smiles in Sleep, so keep them wide-eyed while awake
        // and transition cleanly into their dedicated serene sleeping art on sleep!
        if (id is PetCharacter.Gyn or PetCharacter.Harry)
        {
            cs.IsBlinking = false;
            return;
        }

        if (cs.IsBlinking)
        {
            cs.BlinkHoldTimer -= dt;
            if (cs.BlinkHoldTimer <= 0)
            {
                cs.IsBlinking = false;
                cs.NextBlinkIn = 3.0 + _rng.NextDouble() * 3.6;
            }
        }
        else
        {
            cs.NextBlinkIn -= dt;
            if (cs.NextBlinkIn <= 0)
            {
                cs.IsBlinking = true;
                cs.BlinkHoldTimer = 0.115;
            }
        }
    }

    private void UpdateEyeTracking(PetCharacter id, CharState cs, double dt)
    {
        double targetLookX;
        double targetLookY;

        var (centerX, drawSize) = GetCharacterPlacement(id);
        var desk = GetDeskRect();
        double waistShift = Theme == PetTheme.TomAndJerry ? 1.0 : 4.0;
        double spriteTop = (desk.Top + waistShift) - drawSize * SpriteBank.WaistBaselineRatio;
        var meta = PetSpriteMetadata.Get(id, cs.Pose);

        double eyeStageX = centerX + cs.OffsetX;
        double eyeStageY = meta.HasLiveEyes
            ? spriteTop + ((meta.LeftEye.Cy + meta.RightEye.Cy) * 0.5) * (drawSize / 512.0)
            : spriteTop + drawSize * 0.42;

        bool pureTypingGlance = (_elapsed - _lastKeyPressTime) < 0.70 && (_elapsed - _lastMouseActiveTime) > 1.2;

        if (Theme == PetTheme.TomAndJerry && Slot == PetSlot.Trio && id == PetCharacter.Tom && _tomSneakProgress > 0.45 && (_elapsed - _lastMouseActiveTime) > 0.65)
        {
            targetLookX = 0.85;
            targetLookY = 0.15;
        }
        else if (pureTypingGlance && (Slot != PetSlot.Trio || id == PetCatalog.GetTrioOrder(Theme).Center))
        {
            if (Slot != PetSlot.Trio && ShowDeskProps)
            {
                targetLookX = -0.45 + (_lastKeyCol / 7.0) * 0.30;
                targetLookY = 0.65;
            }
            else
            {
                targetLookX = (_lastKeyCol / 7.0 - 0.5) * 0.65;
                targetLookY = 0.68;
            }
        }
        else
        {
            double eyeScreenX = _windowScreenLeft + eyeStageX * _windowScale;
            double eyeScreenY = _windowScreenTop + eyeStageY * _windowScale;
            double dx = _cursorScreenX - eyeScreenX;
            double dy = _cursorScreenY - eyeScreenY;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            double mag = Math.Min(1.0, dist / 240.0);
            if (dist > 1.0)
            {
                targetLookX = (dx / dist) * mag;
                targetLookY = (dy / dist) * mag;
            }
            else
            {
                targetLookX = 0;
                targetLookY = 0;
            }
        }

        double eyeLerp = 1.0 - Math.Exp(-20.0 * dt);
        cs.LookX += (targetLookX - cs.LookX) * eyeLerp;
        cs.LookY += (targetLookY - cs.LookY) * eyeLerp;
    }

    private void SpawnTypingSparks(double x, double y, int count, bool heavy)
    {
        Color normCol = Theme switch
        {
            PetTheme.Friends => Color.FromRgb(255, 198, 212),
            PetTheme.HarryPotter => Color.FromRgb(255, 224, 96),
            _ => Color.FromRgb(255, 224, 72)
        };
        Color heavyCol = Theme switch
        {
            PetTheme.Friends => Color.FromRgb(255, 128, 162),
            PetTheme.HarryPotter => Color.FromRgb(102, 226, 138),
            _ => Color.FromRgb(255, 138, 42)
        };

        for (int i = 0; i < count; i++)
        {
            double angle = -Math.PI * (0.15 + 0.70 * _rng.NextDouble());
            double speed = (heavy ? 64.0 : 42.0) + _rng.NextDouble() * 36.0;
            SpawnParticle(ParticleKind.Spark, x + (_rng.NextDouble() - 0.5) * 14, y - 6,
                Math.Cos(angle) * speed, Math.Sin(angle) * speed,
                heavy ? 0.38 : 0.26, heavy ? 5.8 : 4.2, heavy ? heavyCol : normCol);
        }
    }

    private void SpawnParticle(ParticleKind kind, double x, double y, double vx, double vy, double lifetime, double size, Color color)
    {
        if (_particles.Count > 36) _particles.RemoveAt(0);
        _particles.Add(new StageParticle
        {
            Kind = kind, X = x, Y = y, Vx = vx, Vy = vy,
            Age = 0, Lifetime = lifetime, Size = size,
            Rotation = (_rng.NextDouble() - 0.5) * 24,
            RotSpeed = (_rng.NextDouble() - 0.5) * 110,
            Color = color
        });
    }

    public void SetPreviewScenario(PetTheme theme, PetSlot slot, string scenario)
    {
        _isPreviewFrozen = true;
        Theme = theme;
        Slot = slot;
        ShowDeskProps = true;
        ShowTrioEasterEgg = true;
        _particles.Clear();
        ResetAllPoses();
        _isSleeping = false;
        _tjDrama = TjDramaPhase.Normal;
        _cheerTimer = 0;
        _calloutTimer = 0;
        _leftMouseDown = false;
        _rightMouseDown = false;
        _leftClickFlash = 0;
        _rightClickFlash = 0;
        _wheelFlash = 0;
        _smoothMouseX = 0.55;
        _smoothMouseY = 0.45;
        Array.Clear(_keyGlow, 0, _keyGlow.Length);
        Array.Clear(_keyHeavyGlow, 0, _keyHeavyGlow.Length);

        switch (scenario)
        {
            case "single_tap":
                _smoothMouseX = 0.14;
                _smoothMouseY = 0.28;
                var id = PetCatalog.GetSingleCharacter(theme, slot);
                _states[(int)id].Pose = CharacterPose.MouseTap;
                _states[(int)id].LookX = -0.65;
                _states[(int)id].LookY = -0.25;
                _leftMouseDown = true;
                _leftClickFlash = 1.0;
                _keyGlow[1, 2] = 1.0;
                SpawnTypingSparks(58, 212, 3, false);
                break;

            case "trio_live":
                _smoothMouseX = 0.72;
                _smoothMouseY = 0.48;
                _leftMouseDown = true;
                _leftClickFlash = 1.0;
                var (l, c, r) = PetCatalog.GetTrioOrder(theme);
                _states[(int)l].Pose = theme == PetTheme.TomAndJerry ? CharacterPose.Idle : CharacterPose.MouseIdle;
                _states[(int)l].LookX = 0.55;
                _states[(int)l].LookY = -0.20;
                _states[(int)c].Pose = CharacterPose.Left;
                _states[(int)c].LookX = 0.45;
                _states[(int)c].LookY = 0.20;
                _states[(int)r].Pose = CharacterPose.MouseIdle;
                _states[(int)r].LookX = 0.55;
                _states[(int)r].LookY = -0.28;
                _keyGlow[1, 4] = 1.0;
                _keyGlow[2, 2] = 0.75;
                SpawnTypingSparks(192, 216, 3, false);
                break;

            case "trio_sleep":
                _isSleeping = true;
                var (sl, sc, sr) = PetCatalog.GetTrioOrder(theme);
                foreach (var sid in new[] { sl, sc, sr })
                    _states[(int)sid].Pose = CharacterPose.Sleep;
                SpawnParticle(ParticleKind.Zzz, 272, 46, 0, 0, 2, 14, Colors.White);
                SpawnParticle(ParticleKind.Zzz, 294, 28, 0, 0, 2, 11, Colors.White);
                break;

            case "trio_cheer":
                var (cl, cc, cr) = PetCatalog.GetTrioOrder(theme);
                _states[(int)cl].Pose = CharacterPose.Special;
                _states[(int)cc].Pose = CharacterPose.Special;
                _states[(int)cr].Pose = CharacterPose.Special;
                if (theme == PetTheme.HarryPotter)
                {
                    _calloutText = "LUMOS!";
                    _calloutIsMagic = true;
                    _calloutTimer = 1.0;
                    SpawnParticle(ParticleKind.Star, 78, 42, 0, 0, 2, 12.0, Color.FromRgb(255, 218, 68));
                    SpawnParticle(ParticleKind.Star, 198, 32, 0, 0, 2, 13.0, Color.FromRgb(255, 234, 114));
                    SpawnParticle(ParticleKind.Star, 356, 42, 0, 0, 2, 12.0, Color.FromRgb(92, 224, 132));
                }
                else if (theme == PetTheme.Friends)
                {
                    SpawnParticle(ParticleKind.Heart, 76, 40, 0, 0, 2, 11.5, Color.FromRgb(255, 110, 146));
                    SpawnParticle(ParticleKind.Star, 198, 32, 0, 0, 2, 12.0, Color.FromRgb(255, 214, 72));
                    SpawnParticle(ParticleKind.Heart, 358, 40, 0, 0, 2, 11.5, Color.FromRgb(255, 134, 168));
                }
                else
                {
                    _calloutText = "GRRR!!";
                    _calloutIsMagic = false;
                    _calloutTimer = 1.0;
                }
                break;
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
        => new(LogicalWidth, LogicalHeight);

    private (double CenterX, double DrawSize) GetCharacterPlacement(PetCharacter id)
    {
        if (Slot == PetSlot.Trio)
        {
            if (Theme == PetTheme.TomAndJerry)
            {
                return id switch
                {
                    PetCharacter.Tom => (82 + _tomSneakProgress * 22.0, 196),
                    PetCharacter.Spike => (362, 204),
                    _ => (196, 186)
                };
            }
            var (l, c, _) = PetCatalog.GetTrioOrder(Theme);
            if (id == l) return (76, 194);
            if (id == c) return (198, 194);
            return (356, 194);
        }

        if (Theme == PetTheme.TomAndJerry)
        {
            double sz = id switch { PetCharacter.Jerry => 198, PetCharacter.Tom => 202, _ => 206 };
            return (122, sz);
        }
        return (126, 206);
    }

    private Rect GetDeskRect()
        => Slot == PetSlot.Trio ? new Rect(10, 204, 436, 52) : new Rect(10, 196, 228, 52);

    private Rect GetKeyboardRect()
    {
        var desk = GetDeskRect();
        double topOff = Theme == PetTheme.TomAndJerry ? 6 : 4;
        return Slot == PetSlot.Trio ? new Rect(134, desk.Top + topOff, 126, 36) : new Rect(18, desk.Top + topOff, 108, 36);
    }

    private Rect GetMousepadRect()
    {
        var desk = GetDeskRect();
        double topOff = Theme == PetTheme.TomAndJerry ? 5 : 3;
        return Slot == PetSlot.Trio ? new Rect(268, desk.Top + topOff, 76, 40) : new Rect(134, desk.Top + topOff, 86, 40);
    }

    private (Point MouseCenter, double CharSlideX, double CharSlideY) ComputeSyncedMouseMotion()
    {
        var pad = GetMousepadRect();
        const double mouseW = 18, mouseH = 23;

        double minX = pad.Left + mouseW * 0.5 + 4.0;
        double maxX = pad.Right - mouseW * 0.5 - 4.0;
        double minY = pad.Top + mouseH * 0.5 + 1.5;
        double maxY = pad.Bottom - mouseH * 0.5 - 3.0;

        double targetX = minX + _smoothMouseX * (maxX - minX);
        double targetY = minY + _smoothMouseY * (maxY - minY);

        double basePawX;
        if (Slot == PetSlot.Trio)
        {
            var rightId = PetCatalog.GetTrioOrder(Theme).Right;
            var (rx, rSize) = GetCharacterPlacement(rightId);
            var rMeta = PetSpriteMetadata.Get(rightId, CharacterPose.MouseIdle);
            double mirroredPawX = 512.0 - rMeta.MousePawX;
            basePawX = rx + (mirroredPawX - 256.0) * (rSize / 512.0);
        }
        else
        {
            var id = PetCatalog.GetSingleCharacter(Theme, Slot);
            var (cx, size) = GetCharacterPlacement(id);
            var meta = PetSpriteMetadata.Get(id, CharacterPose.MouseIdle);
            basePawX = cx + (meta.MousePawX - 256.0) * (size / 512.0);
        }

        double neutralY = (minY + maxY) * 0.5;
        double maxCharSlide = Slot == PetSlot.Trio ? 18.0 : 22.0;
        double charSlideX = Math.Clamp((targetX - basePawX) * 0.88, -maxCharSlide, maxCharSlide);
        double charSlideY = Math.Clamp((targetY - neutralY) * 0.55, -4.5, 4.5);

        return (new Point(targetX, targetY), charSlideX, charSlideY);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var desk = GetDeskRect();
        double deskTopY = desk.Top;
        double waistY = deskTopY + (Theme == PetTheme.TomAndJerry ? 1.0 : 4.0);

        double shakeX = _deskShake > 0.1 ? Math.Sin(_elapsed * 70.0) * _deskShake : 0;
        double shakeY = _deskShake > 0.1 ? Math.Cos(_elapsed * 58.0) * _deskShake * 0.5 : 0;

        dc.PushTransform(new TranslateTransform(shakeX, shakeY));

        var (mouseCenter, mouseSlideX, mouseSlideY) = ComputeSyncedMouseMotion();
        if (ShowDeskProps)
        {
            DrawDesk(dc, desk);
            DrawReactiveKeyboard(dc, GetKeyboardRect());
            DrawReactiveMouse(dc, GetMousepadRect(), mouseCenter);
            if (Slot == PetSlot.Trio)
            {
                if (Theme == PetTheme.TomAndJerry)
                    DrawCheeseProp(dc, desk.Left + 18, desk.Top + 23);
                else if (Theme == PetTheme.Friends)
                    DrawMilkTeaProp(dc, desk.Left + 16, desk.Top + 13);
                else
                    DrawGoldenSnitchProp(dc, desk.Left + 34, desk.Top + 24);
            }
        }
        else
        {
            var ledgeRect = new Rect(desk.Left + 22, deskTopY + 1, desk.Width - 44, 7);
            dc.DrawRoundedRectangle(ShadowBrush, null, new Rect(ledgeRect.X + 2, ledgeRect.Y + 4, ledgeRect.Width, 7), 4, 4);
            dc.DrawRoundedRectangle(DeskFrontBrush, InkPenMed, ledgeRect, 4, 4);
        }

        if (Slot == PetSlot.Trio)
        {
            var (l, c, r) = PetCatalog.GetTrioOrder(Theme);
            DrawFullBodyCharacter(dc, l, waistY, mirrorX: false, extraShiftX: 0, extraShiftY: 0);
            bool rMirror = _isSleeping || _states[(int)r].Pose is CharacterPose.MouseIdle or CharacterPose.MouseTap or CharacterPose.Sleep;
            DrawFullBodyCharacter(dc, r, waistY, mirrorX: rMirror,
                extraShiftX: rMirror && !_isSleeping ? mouseSlideX : 0,
                extraShiftY: rMirror && !_isSleeping ? mouseSlideY : 0);
            DrawFullBodyCharacter(dc, c, waistY, mirrorX: false, extraShiftX: 0, extraShiftY: 0);
        }
        else
        {
            var id = PetCatalog.GetSingleCharacter(Theme, Slot);
            bool holdingMouse = _states[(int)id].Pose is CharacterPose.MouseIdle or CharacterPose.MouseTap;
            DrawFullBodyCharacter(dc, id, waistY, mirrorX: false,
                extraShiftX: holdingMouse && !_isSleeping ? mouseSlideX : 0,
                extraShiftY: holdingMouse && !_isSleeping ? mouseSlideY : 0);
        }

        if (ShowDeskProps)
        {
            if (_leftMouseDown || _leftClickFlash > 0.15)
                DrawClickRipple(dc, new Point(mouseCenter.X - 5.5, mouseCenter.Y + 10.5),
                    Theme == PetTheme.TomAndJerry ? Color.FromRgb(255, 166, 46) : Color.FromRgb(255, 134, 168));
            if (_rightMouseDown || _rightClickFlash > 0.15)
                DrawClickRipple(dc, new Point(mouseCenter.X + 5.5, mouseCenter.Y + 10.5), Color.FromRgb(94, 188, 255));
        }

        if (_calloutTimer > 0)
        {
            double bx = Slot == PetSlot.Trio ? 284 : 168;
            double by = Slot == PetSlot.Trio ? 48 : 42;
            DrawComicCallout(dc, _calloutText, bx, by, Math.Min(1.0, _calloutTimer * 2.5), _calloutIsMagic);
        }

        DrawParticles(dc);
        dc.Pop();
    }

    private void DrawFullBodyCharacter(DrawingContext dc, PetCharacter id, double waistY, bool mirrorX, double extraShiftX, double extraShiftY)
    {
        var cs = _states[(int)id];
        var (centerX, drawSize) = GetCharacterPlacement(id);
        var activePose = _isSleeping
            ? CharacterPose.Sleep
            : (cs.IsBlinking && cs.Pose == GetRestPose(id) ? CharacterPose.Sleep : cs.Pose);
        var bmp = _sprites.Get(id, activePose);
        var meta = PetSpriteMetadata.Get(id, activePose);

        double breathSpeed = _isSleeping ? 1.8 : 3.0;
        double breathAmp = _isSleeping ? 0.018 : 0.011;
        double breath = Math.Sin(_elapsed * breathSpeed + cs.PhaseOffset) * breathAmp;

        double lookTilt = _isSleeping ? 3.0 : (cs.LookX * 1.2 + extraShiftX * 0.09);
        double sneakStretch = (Theme == PetTheme.TomAndJerry && Slot == PetSlot.Trio && id == PetCharacter.Tom && _tjDrama == TjDramaPhase.Normal && _tomSneakProgress > 0.05)
            ? Math.Abs(Math.Sin(_elapsed * 7.5)) * 0.030 * _tomSneakProgress : 0;
        double vibX = cs.Vibrate > 0 ? Math.Sin(_elapsed * 95.0 + cs.PhaseOffset) * 3.0 : 0;

        double reachStretch = -extraShiftY * 0.007;
        double scaleX = 1.0 + cs.Squash * 0.45 - breath * 0.28;
        double scaleY = 1.0 - cs.Squash + breath + sneakStretch + reachStretch;
        double totalTilt = Math.Clamp(cs.TiltDeg + lookTilt, -4.3, 4.3);

        double pivotX = centerX + cs.OffsetX + extraShiftX + vibX;
        double pivotY = waistY + Math.Max(0, extraShiftY * 0.55);

        double spriteTop = pivotY - drawSize * SpriteBank.WaistBaselineRatio;
        double spriteLeft = pivotX - drawSize * 0.5;

        cs.LastHitRect = new Rect(spriteLeft + drawSize * 0.14, spriteTop + drawSize * 0.08, drawSize * 0.72, drawSize * 0.78);

        var tg = new TransformGroup();
        tg.Children.Add(new ScaleTransform(mirrorX ? -scaleX : scaleX, scaleY, pivotX, pivotY));
        tg.Children.Add(new RotateTransform(totalTilt, pivotX, pivotY));

        dc.PushTransform(tg);

        if (meta.HasLiveEyes)
        {
            double localLookX = mirrorX ? -cs.LookX : cs.LookX;
            double s = drawSize / 512.0;
            DrawOneEye(dc, id, meta.LeftEye, spriteLeft, spriteTop, s, localLookX, cs.LookY, _currentKps > 6.5);
            DrawOneEye(dc, id, meta.RightEye, spriteLeft, spriteTop, s, localLookX, cs.LookY, _currentKps > 6.5);
        }

        dc.DrawImage(bmp, new Rect(spriteLeft, spriteTop, drawSize, drawSize));
        dc.Pop();
    }

    private static void DrawOneEye(DrawingContext dc, PetCharacter id, EyeBox eye, double spriteLeft, double spriteTop, double s,
        double lookX, double lookY, bool isExcited)
    {
        double cx = spriteLeft + eye.Cx * s;
        double cy = spriteTop + eye.Cy * s;
        bool isCartoonTj = id is PetCharacter.Jerry or PetCharacter.Tom or PetCharacter.Spike;

        double rx = (eye.Rx + (isCartoonTj ? 3.5 : 5.5)) * s;
        double ry = (eye.Ry + (isCartoonTj ? 3.5 : 6.0)) * s;

        Brush scleraBrush = id == PetCharacter.Tom ? TomScleraBrush : WhiteBrush;
        dc.DrawEllipse(scleraBrush, null, new Point(cx, cy), rx, ry);

        if (!isCartoonTj)
            dc.DrawRectangle(ScleraShadowBrush, null, new Rect(cx - rx, cy - ry, rx * 2.0, ry * 0.36));

        double travelX = eye.Rx * (isCartoonTj ? 0.44 : 0.30) * s;
        double travelY = eye.Ry * (id == PetCharacter.Tom ? 0.34 : (isCartoonTj ? 0.42 : 0.28)) * s;
        double px = cx + Math.Clamp(lookX, -1.0, 1.0) * travelX;
        double py = cy + Math.Clamp(lookY, -1.0, 1.0) * travelY;
        double exScale = isExcited ? 1.06 : 1.0;

        if (id == PetCharacter.Tom)
        {
            double irx = Math.Min(eye.Rx * 0.62, 6.2) * s * exScale;
            double iry = Math.Min(eye.Ry * 0.78, 8.2) * s * exScale;
            dc.DrawEllipse(TomIrisBrush, InkPenThin, new Point(px, py), irx, iry);
            dc.DrawEllipse(InkBrush, null, new Point(px, py), Math.Max(1.6 * s, irx * 0.38), Math.Max(3.5 * s, iry * 0.76));
            dc.DrawEllipse(WhiteBrush, null, new Point(px - 1.8 * s, py - 2.4 * s), 1.6 * s, 1.6 * s);
        }
        else if (id == PetCharacter.Jerry)
        {
            double prx = Math.Min(eye.Rx * 0.46, 6.2) * s * exScale;
            double pry = Math.Min(eye.Ry * 0.38, 10.6) * s * exScale;
            dc.DrawEllipse(InkBrush, null, new Point(px, py), prx, pry);
            dc.DrawEllipse(WhiteBrush, null, new Point(px - 2.0 * s, py - 3.6 * s), 2.1 * s, 2.8 * s);
        }
        else if (id == PetCharacter.Spike)
        {
            double prx = Math.Min(eye.Rx * 0.48, 4.6) * s * exScale;
            double pry = Math.Min(eye.Ry * 0.48, 5.2) * s * exScale;
            dc.DrawEllipse(InkBrush, null, new Point(px, py), prx, pry);
            dc.DrawEllipse(WhiteBrush, null, new Point(px - 1.4 * s, py - 1.7 * s), 1.4 * s, 1.4 * s);
        }
        else
        {
            Brush irisGrad = id == PetCharacter.Harry ? EmeraldIrisGrad : (id == PetCharacter.Draco ? DracoIrisGrad : CaramelIrisGrad);
            Brush glowBrush = id == PetCharacter.Harry ? EmeraldGlowBrush : (id == PetCharacter.Draco ? DracoGlowBrush : CaramelGlowBrush);

            double irx = Math.Min(eye.Rx * 0.80, 18.2) * s * exScale;
            double iry = Math.Min(eye.Ry * 0.88, 19.2) * s * exScale;
            dc.DrawEllipse(irisGrad, ChibiIrisRimPen, new Point(px, py), irx, iry);
            dc.DrawEllipse(glowBrush, null, new Point(px, py + iry * 0.36), irx * 0.62, iry * 0.40);
            dc.DrawEllipse(ChibiPupilBrush, null, new Point(px, py - iry * 0.06), irx * 0.46, iry * 0.46);
            dc.DrawEllipse(WhiteBrush, null, new Point(px - irx * 0.36, py - iry * 0.34), irx * 0.32, iry * 0.30);
            dc.DrawEllipse(WhiteBrush, null, new Point(px + irx * 0.36, py + iry * 0.34), irx * 0.14, iry * 0.14);
        }
    }

    private void DrawDesk(DrawingContext dc, Rect desk)
    {
        dc.DrawRoundedRectangle(ShadowBrush, null, new Rect(desk.Left + 4, desk.Top + 8, desk.Width - 2, desk.Height + 2), 12, 12);
        dc.DrawRoundedRectangle(DeskFrontBrush, InkPenThick, new Rect(desk.Left, desk.Top + 9, desk.Width, desk.Height - 4), 11, 11);
        dc.DrawRoundedRectangle(DeskTopBrush, InkPenThick, new Rect(desk.Left, desk.Top, desk.Width, desk.Height - 9), 11, 11);
        dc.DrawRoundedRectangle(DeskHighlightBrush, null, new Rect(desk.Left + 10, desk.Top + 3.0, desk.Width - 20, 5.0), 3, 3);
        dc.DrawLine(new Pen(DeskRimBrush, 1.2), new Point(desk.Left + 18, desk.Bottom - 5), new Point(desk.Left + 74, desk.Bottom - 5));
        dc.DrawLine(new Pen(DeskRimBrush, 1.2), new Point(desk.Right - 80, desk.Bottom - 5), new Point(desk.Right - 20, desk.Bottom - 5));
    }

    private void DrawReactiveKeyboard(DrawingContext dc, Rect kb)
    {
        dc.DrawRoundedRectangle(KbBaseBrush, InkPenMed, kb, 7, 7);
        var inner = new Rect(kb.Left + 3.5, kb.Top + 3.5, kb.Width - 7, kb.Height - 7);
        dc.DrawRoundedRectangle(KbPlateBrush, null, inner, 4, 4);

        Brush activeCap = Theme switch { PetTheme.Friends => KeyCapActiveFr, PetTheme.HarryPotter => KeyCapActiveHp, _ => KeyCapActiveTj };
        Brush heavyCap = Theme switch { PetTheme.Friends => KeyCapHeavyFr, PetTheme.HarryPotter => KeyCapHeavyHp, _ => KeyCapHeavyTj };

        const int rows = 4, cols = 8;
        double padX = 2.0, padY = 1.8;
        double cellW = (inner.Width - padX * (cols + 1)) / cols;
        double cellH = (inner.Height - padY * (rows + 1)) / rows;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                if (r == 3 && c is 3 or 4 or 5) continue;
                double glow = _keyGlow[r, c];
                bool heavy = _keyHeavyGlow[r, c];

                int span = (r == 3 && c == 2) ? 4 : 1;
                if (r == 3 && c == 2)
                {
                    for (int sc = 2; sc <= 5; sc++)
                        if (_keyGlow[3, sc] > glow) { glow = _keyGlow[3, sc]; heavy = _keyHeavyGlow[3, sc]; }
                }

                double x = inner.Left + padX + c * (cellW + padX);
                double y = inner.Top + padY + r * (cellH + padY);
                double w = cellW * span + padX * (span - 1);
                double pressOffset = glow > 0.05 ? 1.8 * Math.Min(1.0, glow * 1.4) : 0.0;

                dc.DrawRoundedRectangle(KeyCapSideBrush, null, new Rect(x, y + 1.3, w, cellH), 1.8, 1.8);
                dc.DrawRoundedRectangle(glow > 0.12 ? (heavy ? heavyCap : activeCap) : KeyCapIdleBrush, InkPenThin, new Rect(x, y + pressOffset, w, cellH - 0.8), 1.8, 1.8);
            }
        }
    }

    private void DrawReactiveMouse(DrawingContext dc, Rect pad, Point center)
    {
        Brush padOuter = Theme switch { PetTheme.Friends => PadFrBrush, PetTheme.HarryPotter => PadHpBrush, _ => PadTjBrush };
        Brush padInner = Theme switch { PetTheme.Friends => PadFrInner, PetTheme.HarryPotter => PadHpInner, _ => PadTjInner };

        dc.DrawRoundedRectangle(padOuter, InkPenMed, pad, 8, 8);
        dc.DrawRoundedRectangle(padInner, null, new Rect(pad.Left + 3.5, pad.Top + 3.5, pad.Width - 7, pad.Height - 7), 5, 5);

        const double mouseW = 18, mouseH = 23;
        double mx = center.X - mouseW * 0.5;
        double my = center.Y - mouseH * 0.5;

        dc.DrawRoundedRectangle(ShadowBrush, null, new Rect(mx + 1.4, my + 1.8, mouseW, mouseH), 8, 8);
        dc.DrawRoundedRectangle(MouseBodyBrush, InkPenMed, new Rect(mx, my, mouseW, mouseH), 8, 8);

        if (_leftMouseDown || _leftClickFlash > 0.1)
            dc.DrawRoundedRectangle(MouseLeftActiveBrush, null, new Rect(mx + 1.3, my + mouseH * 0.48, mouseW * 0.5 - 1.6, mouseH * 0.48), 4.5, 4.5);
        if (_rightMouseDown || _rightClickFlash > 0.1)
            dc.DrawRoundedRectangle(MouseRightActiveBrush, null, new Rect(mx + mouseW * 0.5 + 0.3, my + mouseH * 0.48, mouseW * 0.5 - 1.6, mouseH * 0.48), 4.5, 4.5);

        dc.DrawLine(InkPenThin, new Point(mx + 1.2, my + mouseH * 0.48), new Point(mx + mouseW - 1.2, my + mouseH * 0.48));
        dc.DrawLine(InkPenThin, new Point(center.X, my + mouseH * 0.48), new Point(center.X, my + mouseH - 1.2));
        dc.DrawRoundedRectangle(_wheelFlash > 0.1 ? KeyCapHeavyTj : MouseWheelBrush, null, new Rect(center.X - 1.4, my + mouseH * 0.54, 2.8, 5.2), 1.3, 1.3);
    }

    private static void DrawCheeseProp(DrawingContext dc, double x, double y)
    {
        var topGeo = new StreamGeometry();
        using (var ctx = topGeo.Open())
        {
            ctx.BeginFigure(new Point(x, y + 5), true, true);
            ctx.LineTo(new Point(x + 30, y - 4), true, false);
            ctx.LineTo(new Point(x + 37, y + 9), true, false);
            ctx.LineTo(new Point(x + 3, y + 12), true, false);
        }
        topGeo.Freeze();

        var sideGeo = new StreamGeometry();
        using (var ctx = sideGeo.Open())
        {
            ctx.BeginFigure(new Point(x, y + 5), true, true);
            ctx.LineTo(new Point(x + 3, y + 12), true, false);
            ctx.LineTo(new Point(x + 37, y + 9), true, false);
            ctx.LineTo(new Point(x + 37, y + 19), true, false);
            ctx.LineTo(new Point(x + 3, y + 23), true, false);
            ctx.LineTo(new Point(x, y + 15), true, false);
        }
        sideGeo.Freeze();

        dc.DrawGeometry(CheeseSideBrush, InkPenThin, sideGeo);
        dc.DrawGeometry(CheeseTopBrush, InkPenThin, topGeo);
        dc.DrawEllipse(CheeseHoleBrush, null, new Point(x + 13, y + 16), 3.0, 2.4);
        dc.DrawEllipse(CheeseHoleBrush, null, new Point(x + 26, y + 14), 2.5, 2.1);
        dc.DrawEllipse(CheeseHoleBrush, null, new Point(x + 20, y + 5), 2.3, 1.6);
    }

    private static void DrawMilkTeaProp(DrawingContext dc, double x, double y)
    {
        var strawPen = new Pen(StrawBrush, 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(InkPenThick, new Point(x + 11, y - 9), new Point(x + 9, y + 3));
        dc.DrawLine(strawPen, new Point(x + 11, y - 9), new Point(x + 9, y + 3));

        var cupGeo = new StreamGeometry();
        using (var ctx = cupGeo.Open())
        {
            ctx.BeginFigure(new Point(x + 1, y + 4), true, true);
            ctx.LineTo(new Point(x + 19, y + 4), true, false);
            ctx.LineTo(new Point(x + 16, y + 28), true, false);
            ctx.LineTo(new Point(x + 4, y + 28), true, false);
        }
        cupGeo.Freeze();
        dc.DrawGeometry(CupBodyBrush, InkPenThin, cupGeo);
        dc.DrawRoundedRectangle(CupLidBrush, InkPenThin, new Rect(x - 1, y + 1, 22, 5), 2.5, 2.5);
        dc.DrawEllipse(PearlBrush, null, new Point(x + 7, y + 24), 1.9, 1.8);
        dc.DrawEllipse(PearlBrush, null, new Point(x + 11, y + 25), 1.9, 1.8);
        dc.DrawEllipse(PearlBrush, null, new Point(x + 14, y + 23.5), 1.8, 1.7);
    }

    private void DrawGoldenSnitchProp(DrawingContext dc, double cx, double cy)
    {
        double flutter = Math.Sin(_elapsed * 16.0) * 8.0;
        // Left fluttering wing
        dc.PushTransform(new RotateTransform(-12 + flutter, cx - 7, cy - 1));
        var lw = new StreamGeometry();
        using (var ctx = lw.Open())
        {
            ctx.BeginFigure(new Point(cx - 6, cy), true, true);
            ctx.QuadraticBezierTo(new Point(cx - 20, cy - 12), new Point(cx - 25, cy - 4), true, false);
            ctx.QuadraticBezierTo(new Point(cx - 18, cy + 3), new Point(cx - 6, cy + 2), true, false);
        }
        lw.Freeze();
        dc.DrawGeometry(SnitchWingBrush, InkPenThin, lw);
        dc.Pop();

        // Right fluttering wing
        dc.PushTransform(new RotateTransform(12 - flutter, cx + 7, cy - 1));
        var rw = new StreamGeometry();
        using (var ctx = rw.Open())
        {
            ctx.BeginFigure(new Point(cx + 6, cy), true, true);
            ctx.QuadraticBezierTo(new Point(cx + 20, cy - 12), new Point(cx + 25, cy - 4), true, false);
            ctx.QuadraticBezierTo(new Point(cx + 18, cy + 3), new Point(cx + 6, cy + 2), true, false);
        }
        rw.Freeze();
        dc.DrawGeometry(SnitchWingBrush, InkPenThin, rw);
        dc.Pop();

        // Golden Snitch orb
        dc.DrawEllipse(ShadowBrush, null, new Point(cx + 1, cy + 7.5), 7.5, 3.0);
        dc.DrawEllipse(SnitchGoldBrush, InkPenThin, new Point(cx, cy), 8.2, 8.2);
        dc.DrawEllipse(SnitchShineBrush, null, new Point(cx - 2.5, cy - 2.6), 2.8, 2.2);
    }

    private static void DrawClickRipple(DrawingContext dc, Point pt, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(pt.X - 5.5, pt.Y + 1.5), false, false);
            ctx.QuadraticBezierTo(new Point(pt.X, pt.Y + 6.5), new Point(pt.X + 5.5, pt.Y + 1.5), true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    private void DrawComicCallout(DrawingContext dc, string text, double cx, double cy, double alpha, bool isMagic)
    {
        dc.PushOpacity(Math.Clamp(alpha, 0, 1));
        var burst = new StreamGeometry();
        const int spikes = 12;
        using (var ctx = burst.Open())
        {
            for (int i = 0; i < spikes * 2; i++)
            {
                double ang = i * Math.PI / spikes - 0.15;
                double rx = (i % 2 == 0) ? 44 : 29;
                double ry = (i % 2 == 0) ? 23 : 14;
                var pt = new Point(cx + Math.Cos(ang) * rx, cy + Math.Sin(ang) * ry);
                if (i == 0) ctx.BeginFigure(pt, true, true);
                else ctx.LineTo(pt, true, false);
            }
        }
        burst.Freeze();
        dc.DrawGeometry(BurstYellowBrush, InkPenMed, burst);

        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            ComicTypeface, 14.5, isMagic ? BurstGoldTextBrush : BurstRedBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point(cx - ft.Width * 0.5, cy - ft.Height * 0.5));
        dc.Pop();
    }

    private void DrawParticles(DrawingContext dc)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var p in _particles)
        {
            double lifeRatio = p.Age / p.Lifetime;
            double alpha = lifeRatio < 0.7 ? 1.0 : 1.0 - (lifeRatio - 0.7) / 0.3;
            dc.PushOpacity(Math.Clamp(alpha, 0, 1));
            dc.PushTransform(new RotateTransform(p.Rotation, p.X, p.Y));

            switch (p.Kind)
            {
                case ParticleKind.Spark:
                    DrawFourPointSpark(dc, p.X, p.Y, p.Size * 1.15, new SolidColorBrush(p.Color));
                    break;
                case ParticleKind.Star:
                    DrawStar(dc, p.X, p.Y, p.Size, p.Size * 0.45, new SolidColorBrush(p.Color));
                    break;
                case ParticleKind.Heart:
                    DrawHeart(dc, p.X, p.Y, p.Size, new SolidColorBrush(p.Color));
                    break;
                case ParticleKind.Cheese:
                    DrawCheeseProp(dc, p.X - 16, p.Y - 10);
                    break;
                case ParticleKind.Sweat:
                    var drop = new StreamGeometry();
                    using (var ctx = drop.Open())
                    {
                        ctx.BeginFigure(new Point(p.X, p.Y - p.Size), true, true);
                        ctx.QuadraticBezierTo(new Point(p.X + p.Size * 0.8, p.Y + p.Size * 0.3), new Point(p.X, p.Y + p.Size * 0.7), true, false);
                        ctx.QuadraticBezierTo(new Point(p.X - p.Size * 0.8, p.Y + p.Size * 0.3), new Point(p.X, p.Y - p.Size), true, false);
                    }
                    drop.Freeze();
                    dc.DrawGeometry(SweatBlueBrush, InkPenThin, drop);
                    break;
                case ParticleKind.Exclaim:
                    var exFt = new FormattedText("!", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, ComicTypeface, p.Size, BurstRedBrush, dpi);
                    dc.DrawEllipse(BurstYellowBrush, InkPenMed, new Point(p.X, p.Y), p.Size * 0.65, p.Size * 0.65);
                    dc.DrawText(exFt, new Point(p.X - exFt.Width * 0.5, p.Y - exFt.Height * 0.52));
                    break;
                case ParticleKind.Zzz:
                    double scale = 0.75 + lifeRatio * 0.55;
                    var zFt = new FormattedText("Z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, ComicTypeface, p.Size * scale, DarkTextBrush, dpi);
                    dc.DrawEllipse(SleepBubbleBrush, InkPenThin, new Point(p.X, p.Y), zFt.Width * 0.75 + 4, zFt.Height * 0.52 + 2);
                    dc.DrawText(zFt, new Point(p.X - zFt.Width * 0.5, p.Y - zFt.Height * 0.5));
                    break;
            }

            dc.Pop();
            dc.Pop();
        }
    }

    private static void DrawHeart(DrawingContext dc, double cx, double cy, double size, Brush fill)
    {
        double s = size * 0.6;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(cx, cy + s * 0.85), true, true);
            ctx.BezierTo(new Point(cx - s * 1.4, cy + s * 0.05), new Point(cx - s * 1.1, cy - s * 1.15), new Point(cx, cy - s * 0.35), true, false);
            ctx.BezierTo(new Point(cx + s * 1.1, cy - s * 1.15), new Point(cx + s * 1.4, cy + s * 0.05), new Point(cx, cy + s * 0.85), true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, InkPenThin, geo);
    }

    private static void DrawFourPointSpark(DrawingContext dc, double cx, double cy, double r, Brush fill)
    {
        double inner = r * 0.32;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            for (int i = 0; i < 8; i++)
            {
                double ang = i * Math.PI * 0.25;
                double rad = (i % 2 == 0) ? r : inner;
                var pt = new Point(cx + Math.Cos(ang) * rad, cy + Math.Sin(ang) * rad);
                if (i == 0) ctx.BeginFigure(pt, true, true);
                else ctx.LineTo(pt, true, false);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(fill, InkPenThin, geo);
    }

    private static void DrawStar(DrawingContext dc, double cx, double cy, double outerR, double innerR, Brush fill)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI * 0.5 + i * Math.PI / 5.0;
                double r = (i % 2 == 0) ? outerR : innerR;
                var pt = new Point(cx + Math.Cos(ang) * r, cy + Math.Sin(ang) * r);
                if (i == 0) ctx.BeginFigure(pt, true, true);
                else ctx.LineTo(pt, true, false);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(fill, InkPenThin, geo);
    }

    private static Brush CreateVerticalGradient(params (double Offset, Color Color)[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0.5, 0.0), EndPoint = new Point(0.5, 1.0) };
        foreach (var (o, c) in stops) g.GradientStops.Add(new GradientStop(c, o));
        g.Freeze();
        return g;
    }

    private static Brush FreezeBrush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Pen FreezePen(Color c, double t)
    {
        var p = new Pen(FreezeBrush(c), t) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        p.Freeze();
        return p;
    }
}
