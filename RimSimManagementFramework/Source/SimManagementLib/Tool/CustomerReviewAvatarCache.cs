using RimWorld;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Verse;

namespace SimManagementLib.Tool
{
    //管理顾客点评头像缓存，负责把离店顾客头像保存为本地 PNG 并在 UI 中读取。
    public static class CustomerReviewAvatarCache
    {
        private const int AvatarSize = 160;
        private static readonly Queue<string> loaded = new();
        private static readonly Dictionary<string, Texture2D> AvatarTextures = new Dictionary<string, Texture2D>();

        //为指定顾客保存头像并返回头像缓存编号。
        public static string SaveAvatar(Pawn pawn, string reviewId)
        {
            if (pawn == null || string.IsNullOrEmpty(reviewId)) return "";
            try
            {
                string directory = AvatarDirectory;
                Directory.CreateDirectory(directory);
                string fileName = Guid.NewGuid().ToString("N") + ".png";
                string path = Path.Combine(directory, fileName);
                RenderTexture portrait = PortraitsCache.Get(
                    pawn,
                    new Vector2(AvatarSize, AvatarSize),
                    Rot4.South,
                    new Vector3(0f, 0f, 0.08f),
                    1.8f,
                    renderHeadgear: true,
                    renderClothes: true);
                Texture2D texture = portrait.CreateTexture2D(TextureFormat.ARGB32, false);
                try { File.WriteAllBytes(path, texture.EncodeToPNG()); }
                finally { UnityEngine.Object.Destroy(texture); }
                return fileName;
            }
            catch (Exception ex)
            {
                Log.Warning("保存顾客点评头像失败: " + ex.Message);
                return "";
            }
        }

        //按头像编号读取本地 PNG 纹理，失败时返回空值。
        public static Texture2D LoadAvatar(string avatarImageId)
        {
            if (string.IsNullOrEmpty(avatarImageId) || Path.GetFileName(avatarImageId) != avatarImageId
                || !avatarImageId.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
            if (AvatarTextures.TryGetValue(avatarImageId, out Texture2D cached))
                return cached;

            string path = Path.Combine(AvatarDirectory, avatarImageId);
            if (!File.Exists(path)) return null;
            Texture2D texture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) return null;
                if (loaded.Count >= 128) RemoveTextureCache(loaded.Dequeue());
                loaded.Enqueue(avatarImageId);
                AvatarTextures[avatarImageId] = texture;
                return texture;
            }
            catch (Exception ex)
            {
                Log.Warning("读取顾客头像失败 " + ex.Message);
                return null;
            }
            finally
            {
                if (!AvatarTextures.ContainsKey(avatarImageId)) UnityEngine.Object.Destroy(texture);
            }
        }

        //另存分支也可能引用同一文件，只释放内存纹理。
        private static void RemoveTextureCache(string avatarImageId)
        {
            if (string.IsNullOrEmpty(avatarImageId))
                return;
            if (!AvatarTextures.TryGetValue(avatarImageId, out Texture2D texture))
                return;

            AvatarTextures.Remove(avatarImageId);
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }

        private static string AvatarDirectory => Path.Combine(GenFilePaths.SaveDataFolderPath, "SimManagementLib", "CustomerReviewAvatars");
    }
}
