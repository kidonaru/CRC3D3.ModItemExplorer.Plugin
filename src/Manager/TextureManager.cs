using System.Collections.Generic;
using System.IO;
using System.Threading;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class TextureManager : ManagerBase
    {
        private Dictionary<string, TexData> _textureFileCache = new Dictionary<string, TexData>(1024);
        private Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>(1024);
        private HashSet<string> _requestTextureFileNameSet = new HashSet<string>();

        private static TextureManager _instance;
        public static TextureManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new TextureManager();
                }
                return _instance;
            }
        }

        public Texture2D GetTexture(string fileName, byte[] textureData = null)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return null;
            }

            // テクスチャ生成済みの場合はキャッシュから取得
            if (_textureCache.TryGetValue(fileName, out var texture))
            {
                return texture;
            }

            // テクスチャデータがある場合はテクスチャ生成
            if (textureData != null && textureData.Length > 0)
            {
                texture = new Texture2D(1, 1);
                texture.LoadImage(textureData);
                texture.wrapMode = TextureWrapMode.Clamp;
                _textureCache[fileName] = texture;
                return texture;
            }

            TexData textureFile = null;
            bool fileLoaded = false;

            // テクスチャファイルがロード済みか確認
            lock (_textureFileCache)
            {
                if (_textureFileCache.TryGetValue(fileName, out textureFile))
                {
                    fileLoaded = true;
                    _textureFileCache.Remove(fileName);
                }
            }

            // テクスチャファイルがロード済みの場合はテクスチャ生成
            if (fileLoaded)
            {
                if (textureFile != null)
                {
                    texture = TextureDecoder.Decode(textureFile, ObjectNames.Icon + fileName, out var error);
                    if (texture == null)
                    {
                        MTEUtils.LogWarning("アイコンを作れません: {0} ({1})", fileName, error);
                    }
                }
                _textureCache[fileName] = texture;
                MTEUtils.LogDebug("[TextureManager] CreateTexture: " + fileName);
                return texture;
            }

            // テクスチャファイルがロードされていない場合はロードリクエスト
            lock (_requestTextureFileNameSet)
            {
                _requestTextureFileNameSet.Add(fileName);
            }

            StartTextureLoadThread();

            MTEUtils.LogDebug("[ModMenuItemManager] RequestTextureLoad: " + fileName);

            return null;
        }

        private Thread _textureLoadThread;
        private volatile bool _isTextureLoadThreadRunning = false;
        private AutoResetEvent _textureLoadEvent = new AutoResetEvent(false);

        private void StartTextureLoadThread()
        {
            if (_textureLoadThread != null && _textureLoadThread.IsAlive)
            {
                _textureLoadEvent.Set();
                return;
            }

            _isTextureLoadThreadRunning = true;
            _textureLoadThread = new Thread(() =>
            {
                var requestedFileNames = new List<string>();

                while (_isTextureLoadThreadRunning)
                {
                    requestedFileNames.Clear();

                    lock (_requestTextureFileNameSet)
                    {
                        if (_requestTextureFileNameSet.Count > 0)
                        {
                            requestedFileNames.AddRange(_requestTextureFileNameSet);
                        }
                    }

                    if (requestedFileNames.Count == 0)
                    {
                        _textureLoadEvent.WaitOne();
                        continue;
                    }

                    foreach (var fileName in requestedFileNames)
                    {
                        var textureFile = LoadTextureFile(fileName);

                        lock (_textureFileCache)
                        {
                            _textureFileCache[fileName] = textureFile;
                        }

                        lock (_requestTextureFileNameSet)
                        {
                            _requestTextureFileNameSet.Remove(fileName);
                        }
                    }
                }
            });

            _textureLoadThread.Start();
        }

        /// <summary>Mod フォルダーの索引から .tex を探して読む。無いか読めなければ null</summary>
        private static TexData LoadTextureFile(string fileName)
        {
            var texFileName = fileName.EndsWith(".tex", System.StringComparison.OrdinalIgnoreCase) ? fileName : fileName + ".tex";
            var path = ModItemManager.instance.modFileIndex?.Resolve(texFileName, null);
            if (path == null)
            {
                MTEUtils.LogWarning("アイコンが Mod フォルダーにありません: {0}", texFileName);
                return null;
            }

            try
            {
                var result = TexParser.Parse(File.ReadAllBytes(path));
                if (!result.Ok)
                {
                    MTEUtils.LogWarning("アイコンを読めません: {0} ({1})", path, result.Error);
                    return null;
                }
                return result.Value;
            }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
            {
                MTEUtils.LogWarning("アイコンを読めません: {0} ({1})", path, e.Message);
                return null;
            }
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            if (plugin.isEnable)
            {
                return;
            }

            lock (_textureFileCache)
            {
                _textureFileCache.Clear();
            }
            lock (_requestTextureFileNameSet)
            {
                _requestTextureFileNameSet.Clear();
            }

            foreach (var texture in _textureCache.Values)
            {
                if (texture != null)
                {
                    Object.Destroy(texture);
                }
            }
            _textureCache.Clear();
        }
    }
}