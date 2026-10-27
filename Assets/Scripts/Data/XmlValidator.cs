using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Schema;

public static class XmlValidator
{
    public static void Validate(string xmlPath, string xsdPath)
    {
        if (!File.Exists(xmlPath) || !File.Exists(xsdPath))
            throw new FileNotFoundException("Missing XML or XSD: " + xmlPath + " / " + xsdPath);
        var schemas = new XmlSchemaSet();
        schemas.Add(null, xsdPath);
        var errors = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = schemas };
        settings.ValidationEventHandler += (sender, args) => errors.Add(args.Message);
        using (var reader = XmlReader.Create(xmlPath, settings))
            while (reader.Read()) { }
        if (errors.Count > 0)
            throw new InvalidDataException("XML validation failed for " + xmlPath + ":\n" + string.Join("\n", errors));
    }
}
