#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Ensures android.permission.VIBRATE is present in the generated Gradle AndroidManifest.xml
    /// without overriding Unity's default UnityPlayerGameActivity manifest.
    /// </summary>
    public class AndroidVibratePermissionPostprocessor : IPostGenerateGradleAndroidProject
    {
        private const string VibratePermission = "android.permission.VIBRATE";

        public int callbackOrder => 99;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                return;
            }

            XmlDocument doc = new XmlDocument();
            doc.Load(manifestPath);

            XmlElement manifest = doc.DocumentElement;
            if (manifest == null)
            {
                return;
            }

            const string androidNs = "http://schemas.android.com/apk/res/android";
            XmlNodeList permissions = manifest.GetElementsByTagName("uses-permission");
            for (int i = 0; i < permissions.Count; i++)
            {
                XmlAttribute nameAttr = permissions[i].Attributes?["android:name"];
                if (nameAttr != null && nameAttr.Value == VibratePermission)
                {
                    return; // Already present
                }
            }

            XmlElement perm = doc.CreateElement("uses-permission");
            XmlAttribute attr = doc.CreateAttribute("android", "name", androidNs);
            attr.Value = VibratePermission;
            perm.Attributes.Append(attr);
            manifest.AppendChild(perm);
            doc.Save(manifestPath);
            Debug.Log("[AndroidVibratePermissionPostprocessor] Added android.permission.VIBRATE to AndroidManifest.xml.");
        }
    }
}
#endif
