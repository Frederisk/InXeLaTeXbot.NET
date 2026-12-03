using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace InXeLaTeXbot;

/// <summary>
/// Helpers for the XML-backed data files. Writes go through a temporary file in the same
/// directory so that a crash cannot leave a truncated database behind.
/// </summary>
internal static class XmlFile {
    public static void SaveAtomic(XDocument document, String filePath) {
        String fullPath = Path.GetFullPath(filePath);
        String? directory = Path.GetDirectoryName(fullPath);
        if (!String.IsNullOrEmpty(directory)) {
            Directory.CreateDirectory(directory);
        }

        String temporaryPath = fullPath + ".tmp";
        XmlWriterSettings settings = new() {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            NewLineChars = Environment.NewLine,
        };

        using (XmlWriter writer = XmlWriter.Create(temporaryPath, settings)) {
            document.Save(writer);
        }

        File.Move(temporaryPath, fullPath, overwrite: true);
    }

    public static XDocument? TryLoad(String filePath, out String? error) {
        error = null;
        if (!File.Exists(filePath)) {
            return null;
        }

        try {
            return XDocument.Load(filePath);
        } catch (XmlException err) {
            error = err.Message;
            return null;
        }
    }
}
