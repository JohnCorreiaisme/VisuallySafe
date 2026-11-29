using System;
using System.IO;
using System.Threading.Tasks;

namespace VisuallySafe
{
    /// <summary>
    /// The extra shields (ransomware watch, website blocklist, self-protection) were removed: they changed other
    /// files and system settings, which security programs treat as suspicious. Microsoft Defender already
    /// has ransomware protection. All that is left is cleaning up what older versions put on the PC.
    /// </summary>
    class Shields : IDisposable
    {
        readonly Engine eng;
        public event Action<string, string, bool> Alert;      // kept so other pages compile; never raised
        public Shields(Engine e) { eng = e; }

        public void Start()
        {
            // Older versions hid a "canary" file in your document folders. Take those away once.
            Task.Run(() =>
            {
                try
                {

                    foreach (var sf in new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic })
                    {
                        string dir = Environment.GetFolderPath(sf);
                        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                        foreach (string name in new[] { "!~visuallysafe-canary.docx", "!~tinyguard-canary.docx" })
                        {
                            string p = Path.Combine(dir, name);
                            try { if (File.Exists(p)) { File.SetAttributes(p, FileAttributes.Normal); File.Delete(p); } } catch { }
                        }
                    }
                }
                catch { }
            });
        }

        public void Tick() { }
        public void Dispose() { }
    }
}
