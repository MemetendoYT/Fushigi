using System.Text.RegularExpressions;
using Silk.NET.OpenGL;

namespace Fushigi.gl
{
    // Lets Fushigi run on OpenGL 4.1 rather than 4.5
    public static class MacSupport
    {

        public static List<int> Bones = new();
        public static uint flipFramebuffer;

        public static string PatchShader(string source, bool isVertexShader)
        {
            source = Regex.Replace(source, @"#extension.*", "");
            source = source.Replace("#version 450 core", "#version 410 core\n" +
                        "int macLoops = 0;\n" +
                        "vec2 unpackHalf2x16(uint v) { " +
                        "return vec2(1.0); }\n" +
                        "uint packHalf2x16(vec2 v) { return 0u; }");

            source = Regex.Replace(source, @"binding = \d+,?", "");
            source = source.Replace("layout ()", "");
            source = Regex.Replace(source, @"while \((.*)\)", "while (($1) && macLoops++ < 512)");

            if (isVertexShader)
            {
                source = source.Replace("out_attr", "shared_attr");

                foreach (int n in Bones)
                    source = source.Replace($"in vec4 in_attr{n};", $"in uvec4 mac_attr{n};\n#define in_attr{n} uintBitsToFloat(mac_attr{n})");
            }
            else
            {
                source = source.Replace("in_attr", "shared_attr");
                source = source.Replace("#version 410 core", "#version 410 core\nlayout(origin_upper_left) in vec4 gl_FragCoord;");
            }

            source = source.Replace("layout ( std430) buffer", "struct");
            source = source.Replace("uint data[];", "uint data[1];");

            source = source.Replace("[4096]", "[1024]");
            return source;
        }

        // Flips the sky framebuffer due to 4.1 not having ClipControl
        public static void FlipFramebuffer(GL gl, uint texture, int w, int h)
        {
            if (flipFramebuffer == 0)
                flipFramebuffer = gl.GenFramebuffer();

            gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, flipFramebuffer);
            gl.FramebufferTexture2D(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, 0);
            gl.BlitFramebuffer(0, 0, w, h, 0, h, w, 0, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        }
    }
}