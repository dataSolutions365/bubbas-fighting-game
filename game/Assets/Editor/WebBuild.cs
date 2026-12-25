using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// Bubba > Build Web Game: makes a version that plays in a browser, plus a zip
/// to upload to itch.io. Both go in game/Builds.
public static class WebBuild
{
    private const string Keep = "Assets/Resources/KeepShaders";

    [MenuItem("Bubba/Build Web Game")]
    public static void Build()
    {
        KeepShaders();
        string name = PlayerSettings.productName;
        bool strip = PlayerSettings.stripEngineCode;
        var level = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL);
        try
        {
            PlayerSettings.productName = "Bubba's Fighting Game";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.stripEngineCode = false; // arenas are built from shapes in code
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true; // works on any web host
            const string dir = "Builds/Web", zip = "Builds/bubbas-fighting-game-web.zip";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/GorillaArena.unity" }, dir, BuildTarget.WebGL, BuildOptions.None);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError("Web build failed. See the messages above.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            FixPage(dir + "/index.html");
            // Saved coins, specials and weapons (Firebase). See game/Web/bubba-firebase.js.
            File.Copy("Web/bubba-firebase.js", dir + "/bubba-firebase.js", true);
            // The intro video that plays over the page while the game loads. See game/Web/intro/bubba-intro.js.
            Directory.CreateDirectory(dir + "/intro");
            foreach (var f in Directory.GetFiles("Web/intro")) File.Copy(f, dir + "/intro/" + Path.GetFileName(f), true);
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(dir, zip);
            Debug.Log("Web game ready: " + Path.GetFullPath(zip));
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(zip);
        }
        finally
        {
            PlayerSettings.productName = name;
            PlayerSettings.stripEngineCode = strip;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, level);
        }
    }

    /// Fill the browser window, and keep phones from drawing more dots than they can handle.
    private static void FixPage(string page)
    {
        string html = File.ReadAllText(page);
        html = Swap(html, "// config.devicePixelRatio = 1;", "config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, /Mobi|Android|iPhone|iPad/i.test(navigator.userAgent) ? 1 : 1.5);");
        html = Swap(html, "fullscreenContainer.style.width = \"1280px\";", "fullscreenContainer.style.width = \"100vw\"; document.body.style.overflow = \"hidden\";");
        html = Swap(html, "fullscreenContainer.style.height = \"720px\";", "fullscreenContainer.style.height = \"100vh\"; document.querySelector(\"#unity-footer\").style.display = \"none\";");
        // Hand the save code (loaded in <head> below) the game once it's running.
        html = Swap(html, "}).then((unityInstance) => {", "}).then((unityInstance) => {\n                if (window.BubbaFirebase) window.BubbaFirebase.attach(unityInstance);");
        html = Swap(html, "let canvas = document.querySelector(\"#unity-canvas\");", "let canvas = document.querySelector(\"#unity-canvas\"); canvas.style.outline = \"none\";");
        // A second visit loads the game from the browser's own copy instead of downloading ~97 MB again.
        // The file names stay the same every build, so each one is asked for with its contents' fingerprint
        // (?v=...): a new build means new addresses, and the copy kept for an address is never out of date.
        // Some hosts (Firebase Hosting with no-cache) never answer "you already have it", so the copy is
        // used without asking ("immutable").
        string folder = Path.GetDirectoryName(page) + "/Build/";
        foreach (var file in new[] { "Web.data.unityweb", "Web.framework.js.unityweb", "Web.wasm.unityweb" })
            html = Swap(html, "buildUrl + \"/" + file + "\",", "buildUrl + \"/" + file + "?v=" + Fingerprint(folder + file) + "\",");
        html = Swap(html, "streamingAssetsUrl: \"StreamingAssets\",", "streamingAssetsUrl: \"StreamingAssets\",\n        cacheControl: function (url) { return /\\?v=/.test(url) ? \"immutable\" : \"no-store\"; },");
        const string full = "let fullscreenContainer = document.querySelector(\"#unity-fullscreen-container\");";
        html = Swap(html, full, full + File.ReadAllText("Assets/Editor/WebTurn.txt"));
        // Opened from an iPhone home screen icon, the page has no browser bars.
        html = Swap(html, "</head>", "  <meta name=\"apple-mobile-web-app-capable\" content=\"yes\">\n    <meta name=\"mobile-web-app-capable\" content=\"yes\">\n    <meta name=\"apple-mobile-web-app-title\" content=\"Champions\">\n    <script src=\"intro/bubba-intro.js?v=1\"></script>\n    <script src=\"bubba-firebase.js?v=1\"></script>\n  </head>");
        // The game's name in the browser tab and under the game. (productName stays the same
        // on purpose: the browser keeps the player's saved settings under it.)
        html = System.Text.RegularExpressions.Regex.Replace(html, "<title>.*?</title>", "<title>" + GameName + "</title>");
        html = System.Text.RegularExpressions.Regex.Replace(html, "(<div id=\"unity-build-title\">).*?(</div>)", "${1}" + GameName + "${2}");
        File.WriteAllText(page, html);
    }

    public const string GameName = "Champions of the Realm";

    /// The first 12 hex digits of the file's SHA-256: changes whenever the file does.
    private static string Fingerprint(string file)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var s = File.OpenRead(file))
            return System.BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").Substring(0, 12).ToLowerInvariant();
    }

    private static string Swap(string html, string from, string to)
    {
        if (!html.Contains(from)) Debug.LogWarning("Web page has changed, could not find: " + from);
        return html.Replace(from, to);
    }

    /// The fighters and arenas make their materials in code. A build leaves out any
    /// shader it can't see being used, so these materials show it the ones we need.
    private static void KeepShaders()
    {
        Directory.CreateDirectory(Keep);
        AssetDatabase.Refresh();
        Save("Plain", "Standard");
        Save("Bumpy", "Standard", "_NORMALMAP");
        Save("Glowing", "Standard", "_EMISSION");
        Save("BumpyGlowing", "Standard", "_NORMALMAP", "_EMISSION");
        Save("Sparks", "Legacy Shaders/Particles/Additive");
        Save("Sprites", "Sprites/Default");
        // Fog is switched on in code too.
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        settings.FindProperty("m_FogStripping").intValue = 1;
        settings.FindProperty("m_FogKeepLinear").boolValue = true;
        settings.FindProperty("m_FogKeepExp").boolValue = true;
        settings.FindProperty("m_FogKeepExp2").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    private static void Save(string file, string shader, params string[] keywords)
    {
        string path = Keep + "/" + file + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var m = new Material(Shader.Find(shader));
        foreach (var k in keywords) m.EnableKeyword(k);
        if (m.IsKeywordEnabled("_EMISSION")) { m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        AssetDatabase.CreateAsset(m, path);
    }
}
