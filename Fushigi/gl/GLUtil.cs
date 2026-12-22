using Silk.NET.OpenGL;

namespace Fushigi.gl
{
    public class GLUtil
    {
        public static void Label(GL gl, ObjectIdentifier type, uint id, string text)
        {
            // OpenGL 4.1 does not support this so we return
            if (OperatingSystem.IsMacOS())
                return;

            gl.ObjectLabel(type, id, (uint)text.Length, text);
        }
    }
}
