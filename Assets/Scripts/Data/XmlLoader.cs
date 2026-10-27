using System;
using System.IO;
using System.Xml.Serialization;

public static class XmlLoader
{
    public static T Read<T>(string fullPath)
    {
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Missing XML configuration", fullPath);
        var serializer = new XmlSerializer(typeof(T));
        using (var stream = File.OpenRead(fullPath))
            return (T)serializer.Deserialize(stream);
    }

#if UNITY_EDITOR
    public static void Write<T>(string fullPath, T data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        string tempPath = fullPath + ".tmp";
        var serializer = new XmlSerializer(typeof(T));
        var settings = new System.Xml.XmlWriterSettings
        {
            Indent = true,
            Encoding = new System.Text.UTF8Encoding(false)
        };
        using (var writer = System.Xml.XmlWriter.Create(tempPath, settings))
            serializer.Serialize(writer, data);
        if (File.Exists(fullPath))
            File.Copy(fullPath, fullPath + ".bak", true);
        File.Copy(tempPath, fullPath, true);
        File.Delete(tempPath);
    }
#endif
}
