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

using FiftyOne.MetaData.Entities;

namespace PropertyGenerator.Builders
{
    internal class MetaDataRustClassBuilder : RustClassBuilderBase<IPropertyMetaData>
    {
        protected override string DataBaseType => "IpIntelligenceDataBase";

        protected override bool DefaultBodies => true;

        protected override string GetPropertyDescription(IPropertyMetaData property)
        {
            return property.Description;
        }

        protected override string GetPropertyName(IPropertyMetaData property)
        {
            return property.Name;
        }

        protected override string GetPropertyUrl(IPropertyMetaData property)
        {
            return property.Url;
        }

        protected override IReadOnlyList<DocumentedValue> GetPropertyValues(
            IPropertyMetaData property)
        {
            return PropertyDocumentation.FromMetaData(property);
        }

        protected override string GetPropertyType(IPropertyMetaData property)
        {
            var type = property.ValueType switch
            {
                // Keep the branches in sync with [CSClassBuilder] and
                // [JavaClassBuilder] !!
                ValueTypeEnum.Int => property.IsList ? "Vec<i32>" : "i32",
                ValueTypeEnum.Bool => property.IsList ? "Vec<bool>" : "bool",
                ValueTypeEnum.Double => property.IsList ? "Vec<f64>" : "f64",
                ValueTypeEnum.String => property.IsList ? "Vec<String>" : "String",
                ValueTypeEnum.Single => property.IsList ? "Vec<f32>" : "f32",
                // IP addresses are surfaced as their textual form in Rust.
                ValueTypeEnum.IP => property.IsList ? "Vec<String>" : "String",
                ValueTypeEnum.JavaScript => property.IsList ? "Vec<String>" : "String",
                ValueTypeEnum.WKBR => property.IsList ? "Vec<String>" : "String",
                ValueTypeEnum.WeightedString => "Vec<WeightedValue<String>>",
                ValueTypeEnum.WeightedInt => "Vec<WeightedValue<i32>>",
                ValueTypeEnum.WeightedDouble => "Vec<WeightedValue<f64>>",
                ValueTypeEnum.WeightedSingle => "Vec<WeightedValue<f32>>",
                ValueTypeEnum.WeightedBool => "Vec<WeightedValue<bool>>",
                ValueTypeEnum.WeightedByte => "Vec<WeightedValue<Vec<u8>>>",
                ValueTypeEnum.WeightedIp => "Vec<WeightedValue<String>>",
                ValueTypeEnum.WeightedWKBR => "Vec<WeightedValue<String>>",
                _ => "String",
            };

            return $"AspectPropertyValue<{type}>";
        }

        protected override string GetStoreGetter(IPropertyMetaData property)
        {
            if (IsWeighted(property.ValueType))
            {
                // The Rust data base stores every weighted property as a weighted
                // string list (its candidate values are strings).
                return "weighted_string";
            }

            return property.ValueType switch
            {
                ValueTypeEnum.Int => "integer",
                ValueTypeEnum.Bool => "boolean",
                ValueTypeEnum.Double => "double",
                ValueTypeEnum.Single => "float",
                _ => "string",
            };
        }

        protected override string GetCoreValueType(IPropertyMetaData property)
        {
            if (IsWeighted(property.ValueType))
            {
                // Weighted lists surface through the dynamic bag as a key-value
                // list of records, each holding the raw weighting under
                // "rawweighting" and the candidate under "value".
                return "KeyValueList";
            }

            return property.ValueType switch
            {
                ValueTypeEnum.Int => "Integer",
                ValueTypeEnum.Bool => "Bool",
                ValueTypeEnum.Double => "Double",
                ValueTypeEnum.Single => "Float",
                ValueTypeEnum.JavaScript => "JavaScript",
                ValueTypeEnum.WKBR => "WktString",
                ValueTypeEnum.String => property.IsList ? "StringList" : "String",
                _ => "String",
            };
        }

        private static bool IsWeighted(ValueTypeEnum valueType)
        {
            return valueType >= ValueTypeEnum.WeightedString
                && valueType <= ValueTypeEnum.WeightedWKBR;
        }
    }
}
