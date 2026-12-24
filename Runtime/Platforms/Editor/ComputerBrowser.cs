using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>The browsers of this computer that <see cref="HiddenBrowser"/> can use: the person's default one first, then the others that the system lists.<br/>
    /// Only Chromium browsers stream a page as pictures. Firefox gives single screenshots, too slow to scroll, and Safari cannot run without a window.</summary>
    internal static class ComputerBrowser {
        internal static IReadOnlyList<string> Installed { get; } = Find();

        private static string[] Find() {
            var places = Application.platform switch {
                RuntimePlatform.WindowsEditor => OnWindows()
              , RuntimePlatform.OSXEditor     => OnMac().Select(InsideMacApp)
              , _                             => OnLinux()
            };
            return places.Where(path => !string.IsNullOrEmpty(path) && File.Exists(path)).Distinct(StringComparer.OrdinalIgnoreCase).Where(IsChromium).ToArray();
        }

        // Every Chromium browser ships this picture pack under its own name, beside the program or in a folder named after its version.
        private static bool IsChromium(string executable) {
            const string pack = "*_100_percent.pak";
            var folder = Path.GetDirectoryName(executable);
            try {
                if (Application.platform is RuntimePlatform.OSXEditor) {
                    var frameworks = Path.Combine(folder, "../Frameworks");
                    return Directory.Exists(frameworks) && Directory.EnumerateFiles(frameworks, pack, SearchOption.AllDirectories).Any();
                }
                return Directory.EnumerateFiles(folder, pack).Any() || Directory.EnumerateDirectories(folder).Any(version => Directory.EnumerateFiles(version, pack).Any());
            } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                return false;
            }
        }

        // Every app whose desktop entry says that it opens web addresses.
        private static IEnumerable<string> OnLinux() {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var folder in new[] { $"{home}/.local/share/applications", "/usr/local/share/applications", "/usr/share/applications" }) {
                if (!Directory.Exists(folder)) continue;
                foreach (var entry in Directory.EnumerateFiles(folder, "*.desktop")) {
                    var lines = File.ReadAllLines(entry);
                    if (!lines.Any(line => line.StartsWith("MimeType=") && line.Contains("x-scheme-handler/https"))) continue;
                    var program = lines.FirstOrDefault(line => line.StartsWith("Exec="))?["Exec=".Length..].Split(' ')[0].Trim('"');
                    if (string.IsNullOrEmpty(program)) continue;
                    if (!program.StartsWith("/")) program = $"/usr/bin/{program}";
                    // The program is often a link to its own folder, or a script for one in /usr/lib.
                    var real = new StringBuilder(4096);
                    if (realpath(program, real) != IntPtr.Zero) yield return real.ToString();
                    yield return $"/usr/lib/{Path.GetFileName(program)}/{Path.GetFileName(program)}";
                }
            }
        }

        // The default browser, then every browser that registered itself with Windows.
        private static IEnumerable<string> OnWindows() {
            const int executable = 2, text = 2;
            const string browsers = @"SOFTWARE\Clients\StartMenuInternet";
            var currentUser = new UIntPtr(0x80000001);
            var machine     = new UIntPtr(0x80000002);
            var name        = new StringBuilder(1024);
            var length      = (uint) name.Capacity;
            if (AssocQueryStringW(0, executable, "https", null, name, ref length) == 0) yield return name.ToString();

            foreach (var root in new[] { currentUser, machine }) {
                if (RegOpenKeyExW(root, browsers, 0, 0x20019, out var key) != 0) continue;
                for (var i = 0u; RegEnumKeyW(key, i, name, name.Capacity) == 0; i++) {
                    var command = new StringBuilder(1024);
                    var bytes   = (uint) command.Capacity * 2;
                    // Written as "C:\\path\\browser.exe", with or without the quotes.
                    if (RegGetValueW(root, $@"{browsers}\{name}\shell\open\command", null, text, IntPtr.Zero, command, ref bytes) == 0) yield return command.ToString().Trim('"');
                }
                RegCloseKey(key);
            }
        }

        // The default browser, then every app that macOS would open a web address with.
        private static IEnumerable<string> OnMac() {
            const uint utf8 = 0x08000100, all = 0xFFFFFFFF;
            var text  = CFStringCreateWithCString(IntPtr.Zero, "https://example.com", utf8);
            var url   = CFURLCreateWithString(IntPtr.Zero, text, IntPtr.Zero);
            var first = LSCopyDefaultApplicationURLForURL(url, all, IntPtr.Zero);
            var apps  = LSCopyApplicationURLsForURL(url, all);
            var paths = new List<string>();
            if (first != IntPtr.Zero) paths.Add(PathOf(first));
            for (var i = 0L; apps != IntPtr.Zero && i < CFArrayGetCount(apps); i++) paths.Add(PathOf(CFArrayGetValueAtIndex(apps, i)));
            foreach (var value in new[] { text, url, first, apps }) {
                if (value != IntPtr.Zero) CFRelease(value);
            }
            return paths;

            static string PathOf(IntPtr app) {
                var path = new byte[1024];
                return CFURLGetFileSystemRepresentation(app, true, path, path.Length) ? Encoding.UTF8.GetString(path, 0, Array.IndexOf(path, (byte) 0)) : null;
            }
        }

        private static string InsideMacApp(string app) {
            var programs = $"{app}/Contents/MacOS";
            if (string.IsNullOrEmpty(app) || !Directory.Exists(programs)) return null;
            var named = $"{programs}/{Path.GetFileNameWithoutExtension(app)}";
            return File.Exists(named) ? named : Directory.EnumerateFiles(programs).FirstOrDefault();
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int AssocQueryStringW(int flags, int what, string scheme, string verb, StringBuilder result, ref uint length);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegOpenKeyExW(UIntPtr root, string path, uint options, int access, out UIntPtr key);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegEnumKeyW(UIntPtr key, uint index, StringBuilder name, int length);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegGetValueW(UIntPtr root, string path, string value, int kind, IntPtr found, StringBuilder data, ref uint bytes);

        [DllImport("libc")]
        private static extern IntPtr realpath(string path, StringBuilder resolved);

        [DllImport("advapi32.dll")]
        private static extern int RegCloseKey(UIntPtr key);

        private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const string CoreServices   = "/System/Library/Frameworks/CoreServices.framework/CoreServices";

        [DllImport(CoreFoundation)]
        private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string text, uint encoding);

        [DllImport(CoreFoundation)]
        private static extern IntPtr CFURLCreateWithString(IntPtr allocator, IntPtr text, IntPtr baseUrl);

        [DllImport(CoreFoundation)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CFURLGetFileSystemRepresentation(IntPtr url, [MarshalAs(UnmanagedType.I1)] bool absolute, byte[] path, long length);

        [DllImport(CoreFoundation)]
        private static extern void CFRelease(IntPtr value);

        [DllImport(CoreFoundation)]
        private static extern long CFArrayGetCount(IntPtr array);

        [DllImport(CoreFoundation)]
        private static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, long index);

        [DllImport(CoreServices)]
        private static extern IntPtr LSCopyApplicationURLsForURL(IntPtr url, uint roles);

        [DllImport(CoreServices)]
        private static extern IntPtr LSCopyDefaultApplicationURLForURL(IntPtr url, uint roles, IntPtr error);
    }
}