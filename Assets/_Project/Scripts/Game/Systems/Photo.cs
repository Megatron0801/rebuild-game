using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Pictures taken by a camera itself. They hold no interface and do not depend on the screen being
    /// drawn: waiting for the end of the frame can hang while the window is in the background.
    /// </summary>
    public static class Photo
    {
        public static Texture2D Take(Camera camera)
        {
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            RenderTexture screen = camera.targetTexture, active = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var photo = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            photo.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            photo.Apply(false, true);
            camera.targetTexture = screen;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            return photo;
        }
    }
}
