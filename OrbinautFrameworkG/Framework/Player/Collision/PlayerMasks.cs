namespace Framework.Player.Collision;

public static class PlayerMasks
{
    public static readonly PlayerMask SonicNormal = new(-8, -16, 7, 15);
    public static readonly PlayerMask SonicSpin = new(-8, -11, 7, 10);
    public static readonly PlayerMask SonicDuck = new(-8, -4, 7, 15);
    public static readonly PlayerMask SonicAttack = new(-24, -24, 23, 23);
    public static readonly PlayerMask TailsNormal = new(-8, -12, 7, 11);
    public static readonly PlayerMask TailsSpin = new(-8, -11, 7, 10);
    public static readonly PlayerMask KnucklesNormal = new(-8, -16, 7, 15);
    public static readonly PlayerMask KnucklesSpin = new(-8, -11, 7, 10);
    public static readonly PlayerMask KnucklesDuck = new(-7, -4, 7, 15);
    public static readonly PlayerMask KnucklesGlide = new(-8, -7, 7, 6);
    public static readonly PlayerMask AmyNormal = new(-8, -13, 7, 12);
    public static readonly PlayerMask AmySpin = new(-8, -9, 7, 8);
    public static readonly PlayerMask AmyAttack1 = new(-10, -17, 22, 16);
    public static readonly PlayerMask AmyAttack2 = new(-23, -17, 9, 16);
    public static readonly PlayerMask AmyAttack3 = new(-18, -24, 9, 16);
    public static readonly PlayerMask AmyAttack4 = new(-10, -26, 24, 16);
    public static readonly PlayerMask AmySpinHammer = new(-25, -25, 24, 24);
}
