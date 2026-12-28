/* *********************************************************************
 * This Original Work is copyright of 51 Degrees Mobile Experts Limited.
 * Copyright 2026 51 Degrees Mobile Experts Limited, Davidson House,
 * Forbury Square, Reading, Berkshire, United Kingdom RG1 3EU.
 *
 * This Original Work is licensed under the European Union Public Licence
 * (EUPL) v.1.2 and is subject to its terms as set out below.
 *
 * If a copy of the EUPL was not distributed with this file, You can obtain
 * one at https://opensource.org/licenses/EUPL-1.2.
 *
 * The 'Compatible Licences' set out in the Appendix to the EUPL (as may be
 * amended by the European Commission) shall be deemed incompatible for
 * the purposes of the Work and the provisions of the compatibility
 * clause in Article 5 of the EUPL shall not apply.
 *
 * If using the Work as, or as part of, a network application, by
 * including the attribution notice(s) required under Article 5 of the EUPL
 * in the end user terms of the application under an appropriate heading,
 * such notice(s) shall fulfill the requirements of that article.
 * ********************************************************************* */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PropertyGenerationTool;

namespace PropertyGenerator.Builders
{
    /// <summary>
    /// Class builder for Rust.
    /// Emits one source file containing a trait of strongly-typed read accessors,
    /// the matching impl block that delegates to the hand-written data base, and a
    /// table pairing each property with its core value type. Methods for getting
    /// info from a property are extracted so the class is not tied to the type of
    /// property, mirroring the C# and Java builders.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    abstract class RustClassBuilderBase<T> : ClassBuilderBase<T>
    {
        /// <summary>
        /// The hand-written data base type the generated impl is implemented for,
        /// and which exposes the by-name store getters delegated to.
        /// </summary>
        protected abstract string DataBaseType { get; }

        /// <summary>
        /// Whether each accessor in the trait has a default body giving no
        /// value with a reason naming the property. An implementation of the
        /// trait outside the crates then keeps compiling when a property is
        /// added, and the data base still reads every property from its
        /// stores.
        /// </summary>
        protected virtual bool DefaultBodies => false;

        /// <summary>
        /// The function the default bodies call, written after the trait.
        /// </summary>
        private const string NotProvidedFunction = "not_provided";

        /// <summary>
        /// The store getter on the data base to delegate to for a property,
        /// e.g. "string", "integer", "boolean", "float", "weighted_string". The
        /// impl calls it with "_at" appended, giving the accessor's slot in
        /// TYPED_PROPERTY_NAMES and the property's name.
        /// </summary>
        protected abstract string GetStoreGetter(T property);

        /// <summary>
        /// The core PropertyValueType variant name a property is published as in
        /// the metadata table, e.g. "String", "Integer", "KeyValueList".
        /// </summary>
        protected abstract string GetCoreValueType(T property);

        /// <summary>
        /// Convert a 51Degrees PascalCase property name into an idiomatic Rust
        /// snake_case accessor name. An underscore is inserted before an upper-case
        /// letter that follows a lower-case letter or a digit, and before an
        /// upper-case letter that starts a word (an upper-case run followed by a
        /// lower-case letter). Trailing digits stay attached to the preceding word.
        /// </summary>
        internal static string ToSnakeCase(string name)
        {
            var cleaned = name.Replace("/", "").Replace("-", "");
            var sb = new StringBuilder();
            for (int i = 0; i < cleaned.Length; i++)
            {
                char c = cleaned[i];
                if (char.IsUpper(c))
                {
                    bool prevLowerOrDigit = i > 0 &&
                        (char.IsLower(cleaned[i - 1]) || char.IsDigit(cleaned[i - 1]));
                    bool prevUpper = i > 0 && char.IsUpper(cleaned[i - 1]);
                    bool nextLower = i + 1 < cleaned.Length && char.IsLower(cleaned[i + 1]);
                    if (i > 0 && (prevLowerOrDigit || (prevUpper && nextLower)))
                    {
                        sb.Append('_');
                    }
                    sb.Append(char.ToLowerInvariant(c));
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        internal string GetGetterName(T property)
        {
            return ToSnakeCase(GetPropertyName(property));
        }

        /// <summary>
        /// The doc text for a property: its metadata description, or a generated
        /// fallback naming the property when the metadata carries no description,
        /// so the accessor always has a non-empty doc comment. A link to the page
        /// with more information, and the table of values the property can
        /// return, follow the description as separate markdown blocks.
        /// </summary>
        private string PropertyDoc(T property)
        {
            var description = GetPropertyDescription(property);
            if (string.IsNullOrWhiteSpace(description))
            {
                description = $"The `{GetPropertyName(property)}` property.";
            }
            else
            {
                description = EscapeForRustdoc(description);
            }

            var doc = new StringBuilder(description);
            var (url, valueTable) = GetPropertyDocumentation(property);
            if (string.IsNullOrWhiteSpace(url) == false)
            {
                // The pointy bracket form of a markdown destination, so that a
                // URL containing brackets of its own cannot end the link
                // early. A literal ">" would still close the destination, so
                // it is percent encoded, which keeps the link working.
                doc.Append("\n\n[More information](<")
                    .Append(url.Trim().Replace(">", "%3E"))
                    .Append(">)");
            }

            if (valueTable.Count > 0)
            {
                // The fence must be longer than the longest backtick run in
                // the table, or a description carrying three backticks would
                // close it early and the remaining rows would be parsed as
                // rustdoc markdown.
                var fence = new string('`', Math.Max(
                    3,
                    valueTable.Max(LongestBacktickRun) + 1));
                doc.Append("\n\nPossible values:\n\n").Append(fence).Append("text");
                foreach (var line in valueTable)
                {
                    doc.Append('\n').Append(line);
                }
                doc.Append('\n').Append(fence);
            }
            return doc.ToString();
        }

        /// <summary>
        /// A metadata description as rustdoc shows it as written: an opening
        /// angle bracket that starts an HTML-like token, such as `<video>`, is
        /// escaped so that rustdoc does not take it for a tag and drop it, and
        /// a bare URL is put in angle brackets so that it becomes a link.
        /// </summary>
        private static string EscapeForRustdoc(string description)
        {
            var escaped = Regex.Replace(description, "<(?=[A-Za-z/])", "\\<");
            return Regex.Replace(escaped, "https?://[^\\s<>)]+", "<$0>");
        }

        /// <summary>
        /// The length of the longest run of consecutive backticks in a line.
        /// </summary>
        private static int LongestBacktickRun(string line)
        {
            var longest = 0;
            var current = 0;
            foreach (var character in line)
            {
                current = character == '`' ? current + 1 : 0;
                longest = Math.Max(longest, current);
            }
            return longest;
        }

        internal void Build(
            string copyright,
            string traitName,
            string moduleDescription,
            string traitDescription,
            IEnumerable<string> uses,
            T[] properties,
            string outputPath)
        {
            var filtered = properties
                .Where(p => Constants.excludedProperties.Contains(GetPropertyName(p)) == false)
                .OrderBy(GetPropertyName)
                .ToArray();

            using var outputStream = new FileStream(outputPath, FileMode.Create);
            using var writer = new StreamWriter(outputStream);

            writer.WriteLine(copyright);
            WriteInnerDoc(writer, moduleDescription);
            // Property descriptions come from the metadata, so some contain bare
            // URLs or angle-bracketed HTML-like tokens (the HTML5 feature-support
            // properties name elements such as `<header>`). EscapeForRustdoc
            // handles the forms seen so far, and the lints are allowed for this
            // generated file so that a form it misses cannot fail a build that
            // denies warnings.
            writer.WriteLine("#![allow(rustdoc::bare_urls, rustdoc::invalid_html_tags)]");
            writer.WriteLine();
            foreach (var use in uses)
            {
                writer.WriteLine($"use {use};");
            }
            writer.WriteLine();

            // Trait.
            if (DefaultBodies)
            {
                traitDescription +=
                    "\n\n" +
                    "Each accessor has a default body that gives no value, with a reason\n" +
                    "naming the property, so an implementation outside these crates keeps\n" +
                    $"compiling when a property is added. [`{DataBaseType}`] reads\n" +
                    "every property from its stores.";
            }
            WriteOuterDoc(writer, traitDescription, "");
            writer.WriteLine($"pub trait {traitName}: AspectData {{");
            for (int i = 0; i < filtered.Length; i++)
            {
                var property = filtered[i];
                WriteOuterDoc(writer, PropertyDoc(property), "    ");
                if (DefaultBodies)
                {
                    writer.WriteLine(
                        $"    fn {GetGetterName(property)}(&self) -> {GetPropertyType(property)} {{");
                    writer.WriteLine(
                        $"        {NotProvidedFunction}(\"{GetPropertyName(property)}\")");
                    writer.WriteLine("    }");
                }
                else
                {
                    writer.WriteLine(
                        $"    fn {GetGetterName(property)}(&self) -> {GetPropertyType(property)};");
                }
                if (i != filtered.Length - 1)
                {
                    writer.WriteLine();
                }
            }
            writer.WriteLine("}");
            writer.WriteLine();

            if (DefaultBodies)
            {
                writer.WriteLine(
                    "/// The no-value an accessor gives when the implementation does not provide");
                writer.WriteLine("/// the property.");
                writer.WriteLine(
                    $"fn {NotProvidedFunction}<T>(name: &str) -> AspectPropertyValue<T> {{");
                writer.WriteLine("    AspectPropertyValue::no_value(format!(");
                writer.WriteLine(
                    $"        \"Property '{{name}}' is not provided by this implementation of {traitName}.\"");
                writer.WriteLine("    ))");
                writer.WriteLine("}");
                writer.WriteLine();
            }

            // Impl that delegates to the store getters, giving each the slot of
            // its property in TYPED_PROPERTY_NAMES, so a reader that resolved
            // the slots once reads by position rather than by name.
            writer.WriteLine($"impl {traitName} for {DataBaseType} {{");
            for (int i = 0; i < filtered.Length; i++)
            {
                var property = filtered[i];
                writer.WriteLine(
                    $"    fn {GetGetterName(property)}(&self) -> {GetPropertyType(property)} {{");
                writer.WriteLine(
                    $"        self.{GetStoreGetter(property)}_at({i}, \"{GetPropertyName(property)}\")");
                writer.WriteLine("    }");
                if (i != filtered.Length - 1)
                {
                    writer.WriteLine();
                }
            }
            writer.WriteLine("}");
            writer.WriteLine();

            // Property value-type table, used to publish per-property metadata.
            writer.WriteLine(
                "/// Every generated property paired with its core value type, in name");
            writer.WriteLine(
                "/// order. The data base uses this to publish per-property metadata.");
            writer.WriteLine(
                "pub const GENERATED_PROPERTY_TYPES: &[(&str, PropertyValueType)] = &[");
            foreach (var property in filtered)
            {
                writer.WriteLine(
                    $"    (\"{GetPropertyName(property)}\", " +
                    $"PropertyValueType::{GetCoreValueType(property)}),");
            }
            writer.WriteLine("];");
            writer.WriteLine();

            // The slot table the impl's getters are given positions in.
            WriteOuterDoc(
                writer,
                Wrap(
                    $"The property each [`{traitName}`] accessor reads, at the slot " +
                    "the accessor passes to its getter, in the order the accessors " +
                    "are declared. A reader resolves the position of each once when " +
                    "its data set loads, so a typed read looks no name up.",
                    78 - "/// ".Length),
                "");
            writer.WriteLine("pub const TYPED_PROPERTY_NAMES: &[&str] = &[");
            foreach (var property in filtered)
            {
                writer.WriteLine($"    \"{GetPropertyName(property)}\",");
            }
            writer.WriteLine("];");
        }

        /// <summary>
        /// Break text into lines of at most the given width at spaces, which
        /// rustfmt leaves as they are, so a line longer than the width holds a
        /// single word.
        /// </summary>
        private static string Wrap(string text, int width)
        {
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach (var word in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }
                if (line.Length > 0)
                {
                    line.Append(' ');
                }
                line.Append(word);
            }
            lines.Add(line.ToString());
            return string.Join("\n", lines);
        }

        /// <summary>
        /// Write a description as one or more `//!` inner doc lines.
        /// </summary>
        private static void WriteInnerDoc(StreamWriter writer, string description)
        {
            foreach (var line in SplitLines(description))
            {
                writer.WriteLine(line.Length == 0 ? "//!" : "//! " + line);
            }
        }

        /// <summary>
        /// Write a description as one or more `///` outer doc lines at the given
        /// indent.
        /// </summary>
        private static void WriteOuterDoc(StreamWriter writer, string description, string indent)
        {
            foreach (var line in SplitLines(description))
            {
                writer.WriteLine(line.Length == 0 ? $"{indent}///" : $"{indent}/// " + line);
            }
        }

        private static IEnumerable<string> SplitLines(string description)
        {
            return (description ?? string.Empty)
                .Replace("\r\n", "\n")
                .Split('\n');
        }
    }
}
