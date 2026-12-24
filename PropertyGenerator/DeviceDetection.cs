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

using FiftyOne.DeviceDetection.Hash.Engine.OnPremise.FlowElements;
using FiftyOne.MetaData.Entities;
using PropertyGenerator;
using PropertyGenerator.Builders;
using System.Xml.Linq;

namespace PropertyGenerationTool
{
    /// <summary>
    /// Generator for Device Detection engines.
    /// </summary>
    public class DeviceDetection : GeneratorBase
    {
        private readonly MetaData _metaData;
        private readonly string _copyright;

        public DeviceDetection(MetaData metaData)
        {
            _metaData = metaData;
            _copyright = ReadCopyright();
        }

        public override void BuildCSharp(string basePath)
        {
            Console.WriteLine(String.Format(
                "Building IDeviceData in '{0}'.",
                new DirectoryInfo(basePath).FullName));
            Directory.CreateDirectory(basePath);
            var builder = new MetaDataCSClassBuilder();
            var interfaceDescription =
                "\t/// Represents a data object containing values relating to a device.\n" +
                "\t/// This includes the hardware, operating system and browser as\n" + 
                "\t/// well as crawler details if the request actually came from a\n" + 
                "\t/// bot or other automated system.";
            var classDescription =
                "\t/// Abstract base class for properties relating to a device.\n" +
                "\t/// This includes the hardware, operating system and browser as\n" +
                "\t/// well as crawler details if the request actually came from a \n" +
                "\t/// bot or other automated system.";

            builder.BuildInterface(
                name: "IDeviceData",
                copyright: _copyright,
                description: interfaceDescription,
                nameSpace: "FiftyOne.DeviceDetection",
                includes: [
                    "FiftyOne.Pipeline.Core.Data.Types",
                ],
                properties: GetProperties(),
                outputPath: basePath + "/IDeviceData.cs");

            Console.WriteLine(String.Format(
                "Building DeviceDataBase.cs in '{0}'.",
                new DirectoryInfo(basePath).FullName));

            builder.BuildClass(
                name: "DeviceDataBase",
                interfaceName: "IDeviceData",
                copyright: _copyright,
                description: classDescription,
                nameSpace: "FiftyOne.DeviceDetection.Shared",
                includes: [
                    "FiftyOne.Pipeline.Core.Data.Types",
                ],
                properties: GetProperties(),
                outputPath: basePath + "/DeviceDataBase.cs");
        }

        public override void BuildJava(string basePath)
        {
            Console.WriteLine(String.Format(
                "Building DeviceData.java for in '{0}'.",
                new DirectoryInfo(basePath).FullName));
            Directory.CreateDirectory(basePath);
            var builder = new MetaDataJavaClassBuilder();

            builder.BuildInterface(
                name: "DeviceData",
                copyright: _copyright,
                description: 
                " * Interface exposing typed accessors for properties related to a device\n" +
                " * returned by a device detection engine.", 
                package: "fiftyone.devicedetection.shared",
                imports: [
                    "fiftyone.pipeline.core.data.types.JavaScript",
                ],
                properties: GetProperties(),
                outputPath: basePath + "/DeviceData.java");

            Console.WriteLine(String.Format(
                "Building DeviceDataBase.java for in '{0}'.",
                new DirectoryInfo(basePath).FullName));

            builder.BuildClass(
                name: "DeviceDataBase",
                interfaceName: "DeviceData",
                copyright: _copyright,
                package: "fiftyone.devicedetection.shared",
                imports: [
                    "fiftyone.pipeline.core.data.types.JavaScript",
                ],
                properties: GetProperties(),
                outputPath: basePath + "/DeviceDataBase.java");
        }

        public override void BuildRust(string basePath)
        {
            Console.WriteLine(String.Format(
                "Building device_data.rs in '{0}'.",
                new DirectoryInfo(basePath).FullName));
            Directory.CreateDirectory(basePath);
            var builder = new MetaDataRustDeviceClassBuilder();

            builder.Build(
                copyright: GetCopyright(),
                traitName: "DeviceData",
                moduleDescription:
                    "Generated strongly-typed read accessors for Device Detection.\n" +
                    "\n" +
                    "This file is produced by the 51Degrees PropertyGenerator tool from the\n" +
                    "common metadata. It defines the [`DeviceData`] trait, one accessor per\n" +
                    "documented property, and implements it for the hand-written\n" +
                    "[`DeviceDataBase`] by delegating to its getters, each given the slot of\n" +
                    "the accessor's property in [`TYPED_PROPERTY_NAMES`] so that it reads\n" +
                    "by the position its reader resolved rather than by name.\n" +
                    "Each property resolves to a single typed value (or a list for the\n" +
                    "list-valued properties).",
                traitDescription:
                    "Strongly-typed read accessors for Device Detection properties.\n" +
                    "\n" +
                    "Covers the hardware, operating system, browser and crawler properties of\n" +
                    "a device. Each accessor returns an [`AspectPropertyValue`] wrapping the\n" +
                    "property's value type, so an absent value carries the no-value reason.",
                uses:
                [
                    "fiftyone_pipeline_core::PropertyValueType",
                    "fiftyone_pipeline_engines::{AspectData, AspectPropertyValue}",
                    "crate::data::DeviceDataBase",
                ],
                properties: GetProperties(),
                outputPath: basePath + "/device_data.rs");
        }

        private static readonly ProductEnum[] DdProducts = [
            ProductEnum.V4Enterprise,
            ProductEnum.V4TAC,
            ProductEnum.V4Free,
        ];

        private static readonly string[] AdditionalPropertyNames = [
            "Profiles"
        ];

        private IPropertyMetaData[] GetProperties()
        {
            var additionalProperties = _metaData.ComponentProperties
                .SelectMany(c => c.Properties)
                .Where(p => AdditionalPropertyNames.Contains(p.Name));

            return _metaData.AllProducts
                .Where(p => DdProducts.Contains(p.Product))
                .SelectMany(p => p.Properties)
                .Union(_metaData.ComponentProperties.Single(c => c.Name == "Metrics").Properties)
                .Union(additionalProperties)
                .DistinctBy(i => i.Name)
                .ToArray();
        }
    }
}
