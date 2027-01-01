namespace SurfGame.Render;

/// <summary>One independent switch per visual upgrade. Nothing in SurfGame.Sim reads this.</summary>
public sealed class VisualSettings
{
    public static readonly string[] Names =
        ["Water shading", "Foam and wake", "Spray", "Sky and haze", "Sun light and shadows", "Surfer shape", "Cliffs and sea stacks", "Wave shape", "Colour and bloom", "Board shape",
         "Water material", "Rock material", "Wetsuit material", "Board material",
         "Low sun", "Sunset sky", "Haze into sky", "Warm and cool light", "Surfer rim light",
         "Light through water", "Lit clouds",
         "Moving surfer", "Full body falls", "Opening scenes",
         "GPU spray and mist"];
    public const int Count = 25;
    readonly bool[] on = new bool[Count];
    public VisualSettings(bool all = true) => SetAll(all);
    public bool this[int i] { get => on[i]; set => on[i] = value; }
    public bool Water => on[0]; public bool Foam => on[1]; public bool Spray => on[2]; public bool Sky => on[3]; public bool Light => on[4];
    public bool Surfer => on[5]; public bool Coast => on[6]; public bool Wave => on[7]; public bool Post => on[8]; public bool Board => on[9];
    public bool WaterMat => on[10]; public bool RockMat => on[11]; public bool Wetsuit => on[12]; public bool BoardMat => on[13];
    public bool LowSun => on[14]; public bool Dusk => on[15]; public bool Air => on[16]; public bool Warm => on[17]; public bool Rim => on[18];
    public bool Through => on[19]; public bool Clouds => on[20];
    public bool Moving => on[21]; public bool Falls => on[22]; public bool Opening => on[23];
    /// <summary>Replaces the older spray while it is on.</summary>
    public bool Particles => on[24];
    public bool AnyShape => Surfer || Coast || Wave || Board;
    public bool AllOn => on.All(b => b);
    /// <summary>Generated shapes with flat colours: every shape on, every shading effect off.</summary>
    public void SetFlat() { for (int i = 0; i < 21; i++) on[i] = i is 5 or 6 or 7 or 9; }
    public void SetAll(bool v) => Array.Fill(on, v);
}
