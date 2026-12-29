using Fushigi.agl;
using Fushigi.env;
using Fushigi.util;
using ImGuiNET;
using System.Numerics;

namespace Fushigi.ui.widgets
{
    public class AglCurveEditor
    {
        public List<Key> Keys = new List<Key>();

        private float[] CurveData;
        private AglCurve.CurveType Type;
        private EnvPalette.EnvSkyLut Lut;
        private EnvPalette EnvPalette;
        private string Label;
        private Vector2 mouseDownPos;

        private int KeyCount = 1;

        private Key draggingKey = null;
        private int draggingHandle = -1;

        public void Load(EnvPalette.EnvSkyLut lut, string label, EnvPalette envPalette)
        {
            if (lut == null)
                return;

            Label = label;
            EnvPalette = envPalette;
            Lut = lut;
            Type = AglCurve.CurveType.Linear;

            if(lut.Curve != null)
                Type = lut.Curve.GetCurveType();

            CurveData = new float[] { 0f, 1f };

            if (lut.Curve != null)
                CurveData = lut.Curve.Data.ToArray();

            Keys.Clear();

            switch (Type)
            {
                case AglCurve.CurveType.Linear: //value list
                    LoadLinear(CurveData);
                    break;
                case AglCurve.CurveType.Hermit: //value + slope
                    LoadHermite(CurveData);
                    break;
                case AglCurve.CurveType.Hermit2D:
                case AglCurve.CurveType.Hermit2DSmooth://value + in slope + out slope
                    LoadHermite2D(CurveData);
                    break;
                case AglCurve.CurveType.Linear2D: //position + value
                    LoadLinear2D(CurveData);
                    break;
            }
            KeyCount = Keys.Count;
        }
  
        public void Render()
        {

            if (Label == "Top")
            {
                if (EnvPalette.Sky.LutTexTop.Curve != null)
                {
                    EnvPalette.Sky.LutTexTop.Curve.Data = CurveData.ToList();
                }
                EnvPalette.Sky.LutTexTop.ColorBegin = Lut.ColorBegin;
                EnvPalette.Sky.LutTexTop.ColorMiddle = Lut.ColorMiddle;
                EnvPalette.Sky.LutTexTop.ColorEnd = Lut.ColorEnd;

            }

            var width = ImGui.GetWindowWidth() - 100;

            ImGui.SetNextItemWidth(150 * MainWindow.dpiScale);

            bool isSinCos = Type is AglCurve.CurveType.Sin or AglCurve.CurveType.Cos or AglCurve.CurveType.SinPow2;
            if (ImGui.BeginCombo("##CurveTypes", Type.ToString()))
            {
                foreach (var type in Enum.GetValues<AglCurve.CurveType>())
                {
                    if (ImGui.Selectable(type.ToString()))
                    {
                        Type = type;
                        Lut.Curve.Type = type.ToString();

                        if (KeyCount < 2)
                        {
                            Keys.Clear();
                            Keys.Add(new Key());
                            Keys.Add(new Key() { Value = 1f });
                            KeyCount = 2;
                        }

                        GenerateCurve();
                    }
                }

                ImGui.EndCombo();
            }

            if (!isSinCos)
            {
                ImGui.SameLine();
                ImGui.SetNextItemWidth(150 * MainWindow.dpiScale);
                if (ImGui.InputInt("##Key Count", ref KeyCount, 1, 1))
                {
                    if (KeyCount <= 0)
                        KeyCount = 1;

                    if (KeyCount > Keys.Count)
                        KeyCount = Keys.Count + 1;

                    if (Keys.Count < KeyCount)
                        Keys.Add(new Key());
                    else if (Keys.Count > KeyCount)
                    {
                        var last = Keys.Last();
                        if (last.Value == 0)
                            Keys.Remove(last);
                    }

                    GenerateCurve();
                }
            }

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * MainWindow.dpiScale);
            float intensity = Lut.Intensity;
            if (ImGui.DragFloat("##Intensity", ref intensity, 0.01f))
                Lut.Intensity = intensity;

            var pos = ImGui.GetCursorPos();

            int yOffset = 0;
            if (isSinCos)
            {
                ImGui.SetNextItemWidth(150 * MainWindow.dpiScale);
                ImGui.DragFloat("Frequency", ref CurveData[0], 0.1f);

                ImGui.SameLine();
                ImGui.SetNextItemWidth(150 * MainWindow.dpiScale);
                ImGui.DragFloat("Amplitude", ref CurveData[1], 0.01f);
                Lut.Curve.Data = CurveData.ToList();
                yOffset = 40;
            }

            int height = Math.Max((int)ImGui.GetContentRegionAvail().Y - 50, 50);

            ImGui.SetCursorPosX(pos.X + 40);
            ImGui.SetCursorPosY(pos.Y + yOffset);

            DrawGradientTop(Lut, "gradient");

            ImGui.SetCursorPosX(pos.X + 40);
            ImGui.SetCursorPosY(pos.Y + yOffset + 40);

            var screenPos = ImGui.GetCursorScreenPos();
            var scaleFactor = new Vector2(width, height);

            CalculateGradientBG(Lut, screenPos, (int)width, height);
            RenderGrid(width, height);
            RenderInterpolatedCurve(width, height);

            Vector4[] colors = Lut.UseMiddleColor ?
                new Vector4[] { Lut.ColorBegin.ToVector4(), Lut.ColorMiddle.ToVector4(), Lut.ColorEnd.ToVector4() } :
                new Vector4[] { Lut.ColorBegin.ToVector4(), Lut.ColorEnd.ToVector4(), Lut.ColorEnd.ToVector4() };

            Vector4 LerpBetweenColors(Vector4 a, Vector4 b, Vector4 c, float t)
            {
                if (!Lut.UseMiddleColor)
                    return Vector4.Lerp(a, b, t);

                if (t < 0.5f)
                    return Vector4.Lerp(a, b, t / 0.5f);
                else
                    return Vector4.Lerp(b, c, (t - 0.5f) / 0.5f);
            }

            if (ImGui.IsMouseReleased(0))
            {
                draggingKey = null;
                draggingHandle = -1;
            }

            ImGui.Dummy(new Vector2(width, height));

            if (isSinCos)
                return;

            for (int i = 0; i < KeyCount; i++)
            {
                float time = i / (KeyCount - 1f);
                float x = i == 0 ? 0 : width * time;

                var key = Keys[i];
                var keyPos = screenPos + new Vector2(x, 0 + key.Value * height);

                float handleLength = 0.08f;

                Vector2 dirIn = AngleToDir(key.AngleIn);
                Vector2 cpIn = keyPos + dirIn * handleLength * scaleFactor;

                bool hoveredKey = (ImGui.GetMousePos() - keyPos).Length() < 10f;
                bool hoveredIn = (ImGui.GetMousePos() - cpIn).Length() < 6f;

                if (this.Type == AglCurve.CurveType.Linear)
                    hoveredIn = false;

                    if (ImGui.IsMouseClicked(0))
                {
                    if (hoveredIn)
                    {
                        draggingKey = key;
                        draggingHandle = 0;
                    }
                    else if (hoveredKey)
                    {
                        draggingKey = key;
                        draggingHandle = -1;
                        key.PrevValue = key.Value;
                        mouseDownPos = ImGui.GetMousePos();
                    }
                }

                if (ImGui.IsMouseDown(0) && draggingKey == key)
                {
                    GenerateCurve();
                    if (draggingHandle == 0)
                    {
                        Vector2 delta = ImGui.GetMousePos() - keyPos;
                        key.AngleIn = MathF.Atan2(delta.Y, delta.X) * MathUtil.Rad2Deg;
                        key.SlopeIn = -(delta.Y / height) * 2.5f;
                        GenerateCurve();
                    }
                    else if (draggingHandle == -1)
                    {
                        Vector2 delta = ImGui.GetMousePos() - mouseDownPos;
                        float diff = -delta.Y * (1.0f / height);
                        key.Value = Math.Clamp(key.PrevValue - diff, 0, 1f);

                        GenerateCurve();
                    }
                }

                var color = LerpBetweenColors(colors[0], colors[1], colors[2], key.Value);
                var keyColor = ImGui.ColorConvertFloat4ToU32(color);


                if (this.Type != AglCurve.CurveType.Linear)
                    ImGui.GetWindowDrawList().AddLine(keyPos, cpIn, 0xFFFFFFFF);

                ImGui.GetWindowDrawList().AddCircleFilled(keyPos, 10, 0xFFFFFFFF);
                ImGui.GetWindowDrawList().AddCircleFilled(keyPos, 8, keyColor);

                if (this.Type != AglCurve.CurveType.Linear)
                    ImGui.GetWindowDrawList().AddCircleFilled(cpIn, 5, 0xFFFFFFFF);
            }
        }

        private Vector2 AngleToDir(float angleDeg)
        {
            float rad = angleDeg * MathUtil.Deg2Rad;
            return new Vector2(MathF.Cos(rad), MathF.Sin(rad));
        }

        private void GenerateCurve()
        {
            if (Type == AglCurve.CurveType.Hermit2DSmooth)
            {
                Type = AglCurve.CurveType.Hermit2D;
                Lut.Curve.Type = "Hermit2D";
            }

            for (int i = 0; i < KeyCount; i++)
                Keys[i].Time = i / MathF.Max(KeyCount - 1, 1);

            if (this.Type == AglCurve.CurveType.Hermit)
            {
                float[] data = new float[KeyCount * 2];
                for (int i = 0; i < KeyCount; i++)
                {
                    data[i * 2] = this.Keys[i].Value;
                    data[i * 2 + 1] = this.Keys[i].SlopeIn;
                }
                this.Lut.Curve.Data = data.ToList();
            }
            else if (this.Type == AglCurve.CurveType.Hermit2D)
            {
                float[] data = new float[KeyCount * 3];
                for (int i = 0; i < KeyCount; i++)
                {
                    data[i * 3] = this.Keys[i].Time;
                    data[i * 3 + 1] = this.Keys[i].Value;
                    data[i * 3 + 2] = this.Keys[i].SlopeIn;
                }
                this.Lut.Curve.Data = data.ToList();
            }
            else if (this.Type == AglCurve.CurveType.Linear2D)
            {
                float[] data = new float[KeyCount * 2];
                for (int i = 0; i < KeyCount; i++)
                {
                    data[i * 2] = this.Keys[i].Time;
                    data[i * 2 + 1] = this.Keys[i].Value;
                }
                this.Lut.Curve.Data = data.ToList();
            }
            else
            {
                float[] data = new float[KeyCount];
                for (int i = 0; i < KeyCount; i++)
                    data[i] = this.Keys[i].Value;

                if(this.Lut.Curve != null)
                    this.Lut.Curve.Data = data.ToList();
            }
            if (this.Lut.Curve != null)
                this.CurveData = this.Lut.Curve.Data.ToArray();
        }

        public void RenderGrid(float width, float height)
        {
            var screenPos = ImGui.GetCursorScreenPos();

            int num_w = 11;
            int num_h = 11;

            for (int x = 0; x < num_w; x++)
            {
                for (int y = 0; y < num_h; y++)
                {
                    float posX = x * 0.1f * width;
                    float posY = height - y * 0.1f * height;

                    ImGui.GetWindowDrawList().AddLine(
                        screenPos + new Vector2(posX, posY),
                        screenPos + new Vector2((width * (num_w - 1) * 0.1f), posY), 0xFF555555);

                    ImGui.GetWindowDrawList().AddLine(
                        screenPos + new Vector2(posX, posY),
                        screenPos + new Vector2(posX, (num_h - 1) * 0.1f), 0xFF555555);
                }
            }
        }

        public void RenderInterpolatedCurve(float width, float height)
        {
            var screenPos = ImGui.GetCursorScreenPos();

            Vector2 GetCurvePos(int index)
            {
                float time = index / (height - 1f);

                float x = Math.Clamp(AglCurve.Interpolate(CurveData, Type, time), 0f, 1f);
                return new Vector2((time * width), 0 + x * height);
            }

            for (int i = 1; i < height; i++)
            {
                var pos = screenPos + GetCurvePos(i - 1);
                var pos2 = screenPos + GetCurvePos(i);

                ImGui.GetWindowDrawList().AddLine(pos, pos2, 0xFFFFFFFF);
            }
        }

        private void DrawGradientTop(EnvPalette.EnvSkyLut lut, string label)
        {
            var start = lut.ColorBegin.ToVector4();
            var middle = lut.ColorMiddle.ToVector4();
            var end = lut.ColorEnd.ToVector4();

            if (ImGui.ColorEdit4($"Start Color##{label}start", ref start, ImGuiColorEditFlags.NoInputs))
            {
                lut.ColorBegin = new EnvPalette.Color(start);
            }

            ImGui.SameLine();

            if (lut.UseMiddleColor)
            {
                if (ImGui.ColorEdit4($"Middle Color##{label}mid", ref middle, ImGuiColorEditFlags.NoInputs))
                {
                    lut.ColorMiddle = new EnvPalette.Color(middle);
                }
            }

            ImGui.SameLine();

            if (ImGui.ColorEdit4($"End Color##{label}end", ref end, ImGuiColorEditFlags.NoInputs))
            {
                lut.ColorEnd = new EnvPalette.Color(end);
            }

        }

        public void CalculateGradientBG(EnvPalette.EnvSkyLut lut, Vector2 screenPos, int width, float height)
        {
            Vector4[] colors = lut.UseMiddleColor ?
                new Vector4[] { lut.ColorBegin.ToVector4(), lut.ColorMiddle.ToVector4(), lut.ColorEnd.ToVector4() } :
                new Vector4[] { lut.ColorBegin.ToVector4(), lut.ColorEnd.ToVector4(), lut.ColorEnd.ToVector4() };

            Vector4 LerpBetweenColors(Vector4 a, Vector4 b, Vector4 c, float t)
            {
                //bottom to top
                if (!lut.UseMiddleColor)
                    return Vector4.Lerp(a, b, t);

                if (t < 0.5f) // Bottom to middle
                    return Vector4.Lerp(a, b, t / 0.5f);
                else // Middle to top
                    return Vector4.Lerp(b, c, (t - 0.5f) / 0.5f);
            }

            for (int i = 0; i < width; i++)
            {
                float time = i / (width - 1f);

                //Use "X" to lerp between the colors to get
                Vector4 color = LerpBetweenColors(colors[2], colors[1], colors[0], time);

                ImGui.GetWindowDrawList().AddRectFilled(
                    screenPos + new Vector2(0, height - time * height - 1),
                    screenPos + new Vector2(width, height - time * height + 1), ImGui.ColorConvertFloat4ToU32(color));
            }
        }


        private void LoadLinear(float[] curve)
        {
            float num_keys = curve.Length;
            for (int i = 0; i < num_keys; i++)
            {
                Keys.Add(new Key() { Value = curve[i], });
            }
        }

        private void LoadHermite(float[] curve)
        {
            float num_keys = curve.Length / 2;
            for (int i = 0; i < num_keys; i++)
            {
                Keys.Add(new Key()
                {
                    Value = curve[i * 2],
                    SlopeIn = curve[i * 2 + 1],
                    SlopeOut = curve[i * 2 + 1],
                });
            }
        }

        private void LoadHermite2D(float[] curve)
        {
            float num_keys = curve.Length / 3;
            for (int i = 0; i < num_keys; i++)
            {
                Keys.Add(new Key()
                {
                    Time = curve[i * 3],
                    Value = curve[i * 3 + 1],
                    SlopeIn = curve[i * 3 + 2],
                });
            }
        }

        private void LoadLinear2D(float[] curve)
        {
            int num_keys = curve.Length / 2;
            for (int i = 0; i < num_keys; i++)
            {
                Keys.Add(new Key()
                {
                    Time = curve[i * 2],
                    Value = curve[i * 2 + 1],
                });
            }
        }

        public class Key
        {
            public float Value;
            public float SlopeIn;
            public float SlopeOut;
            public float Time;

            public float PrevValue;
            public float PrevSlopeIn;
            public float PrevSlopeOut;
            public float AngleIn = 180f;
        }
    }
}