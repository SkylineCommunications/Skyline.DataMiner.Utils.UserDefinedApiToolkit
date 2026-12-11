namespace Skyline.DataMiner.Utils.UserDefinedApiToolkit.Build.OpenApi
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Reflection;
	using System.Text;

	using Microsoft.OpenApi;

	internal class ComponentRegistry
	{
		private readonly OpenApiDocument _doc;
		private readonly HashSet<string> _registered = new HashSet<string>(StringComparer.Ordinal);
		private readonly Dictionary<string, string> _componentNames = new Dictionary<string, string>(StringComparer.Ordinal);
		private readonly Dictionary<string, string> _typesByComponentName = new Dictionary<string, string>(StringComparer.Ordinal);

		internal ComponentRegistry(OpenApiDocument doc)
		{
			_doc = doc;
		}

		/// <summary>
		/// Returns a $ref for complex types (and registers them in components/schemas),
		/// or an inline schema for primitives.
		/// </summary>
		/// <param name="type">The type to get or register an OpenAPI schema for.</param>
		/// <returns>The OpenAPI schema for <paramref name="type"/>, or <c>null</c> if <paramref name="type"/> is <c>null</c>.</returns>
		public IOpenApiSchema? GetOrRegisterSchema(Type type)
		{
			if (type is null)
			{
				return null;
			}

			// Dictionaries — return object schema with additionalProperties, recurse for the value type
			var dictionaryValueType = GetStringDictionaryValueType(type);
			if (dictionaryValueType is not null)
			{
				return new OpenApiSchema
				{
					Type = JsonSchemaType.Object,
					AdditionalProperties = GetOrRegisterSchema(dictionaryValueType),
				};
			}

			// Collections — return array schema, recurse for the element type
			if (type.IsArray || IsGenericCollection(type))
			{
				var elementType = TypeHelper.GetElementType(type);
				return new OpenApiSchema
				{
					Type = JsonSchemaType.Array,
					Items = GetOrRegisterSchema(elementType),
				};
			}

			// Leaf types (primitives, enums, guid, timespan, sdm object references) — inline, no registration needed.
			var leafSchema = ComponentFactory.Create(type);
			if (leafSchema != null)
			{
				return leafSchema;
			}

			if (!type.IsClass)
			{
				return null;
			}

			// Reserve the slot before recursing into properties, so self-referencing types resolve to a $ref instead of recursing infinitely.
			var typeKey = GetTypeKey(type);
			var componentName = GetComponentName(type);
			if (!_registered.Add(typeKey))
			{
				return new OpenApiSchemaReference(componentName);
			}

			var schema = BuildComplexSchema(type);
			_doc.Components!.Schemas![componentName] = schema;

			return new OpenApiSchemaReference(componentName);
		}

		private OpenApiSchema BuildComplexSchema(Type type)
		{
			var schema = new OpenApiSchema
			{
				Type = JsonSchemaType.Object,
				Properties = new Dictionary<string, IOpenApiSchema>(),
			};

			foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				var propSchema = GetOrRegisterSchema(property.PropertyType);
				if (propSchema is null)
				{
					continue;
				}

				schema.Properties[property.Name] = propSchema;
			}

			return schema;
		}

		private static Type? GetStringDictionaryValueType(Type type)
		{
			var candidateTypes = new[] { type }.Concat(type.GetInterfaces());
			foreach (var candidateType in candidateTypes)
			{
				if (!candidateType.IsGenericType)
				{
					continue;
				}

				var genericTypeDefinition = candidateType.GetGenericTypeDefinition();
				if (genericTypeDefinition.Name != "IDictionary`2" &&
					genericTypeDefinition.Name != "IReadOnlyDictionary`2")
				{
					continue;
				}

				var genericArguments = candidateType.GetGenericArguments();
				if (String.Equals(genericArguments[0].FullName, typeof(string).FullName, StringComparison.Ordinal))
				{
					return genericArguments[1];
				}
			}

			return null;
		}

		private bool IsGenericCollection(Type type)
		{
			return type.IsGenericType &&
				(type.GetGenericTypeDefinition().Name == "IEnumerable`1" ||
				 type.GetInterfaces()
					 .Any(i => i.IsGenericType && i.GetGenericTypeDefinition().Name == "IEnumerable`1"));
		}

		private string GetComponentName(Type type)
		{
			var typeKey = GetTypeKey(type);
			if (_componentNames.TryGetValue(typeKey, out var existingName))
			{
				return existingName;
			}

			var preferredName = SanitizeComponentName(GetTypeIdentity(type));

			var componentName = preferredName;
			if (_typesByComponentName.TryGetValue(componentName, out var existingTypeKey) &&
				!String.Equals(existingTypeKey, typeKey, StringComparison.Ordinal))
			{
				componentName = SanitizeComponentName(GetTypeIdentity(type));
			}

			var suffix = 2;
			while (_typesByComponentName.TryGetValue(componentName, out existingTypeKey) &&
				!String.Equals(existingTypeKey, typeKey, StringComparison.Ordinal))
			{
				componentName = $"{preferredName}_{suffix++}";
			}

			_componentNames[typeKey] = componentName;
			_typesByComponentName[componentName] = typeKey;
			return componentName;
		}

		private static string GetTypeKey(Type type)
		{
			return type.AssemblyQualifiedName ?? type.FullName ?? type.Name;
		}

		private static string GetTypeIdentity(Type type)
		{
			if (type.IsArray)
			{
				return $"{GetTypeIdentity(type.GetElementType()!)}_Array";
			}

			if (!type.IsGenericType)
			{
				return type.FullName ?? type.Name;
			}

			var genericTypeDefinition = type.GetGenericTypeDefinition();
			var definitionName = RemoveGenericArity(genericTypeDefinition.FullName ?? genericTypeDefinition.Name);
			var argumentNames = type.GetGenericArguments().Select(GetTypeIdentity);

			return $"{definitionName}_{String.Join("_", argumentNames)}";
		}

		private static string RemoveGenericArity(string typeName)
		{
			var builder = new StringBuilder(typeName.Length);

			for (var i = 0; i < typeName.Length; i++)
			{
				if (typeName[i] != '`')
				{
					builder.Append(typeName[i]);
					continue;
				}

				while (i + 1 < typeName.Length && Char.IsDigit(typeName[i + 1]))
				{
					i++;
				}
			}

			return builder.ToString();
		}

		private static string SanitizeComponentName(string name)
		{
			var builder = new StringBuilder(name.Length);

			foreach (var character in name)
			{
				if ((character >= 'a' && character <= 'z') ||
					(character >= 'A' && character <= 'Z') ||
					(character >= '0' && character <= '9') ||
					character == '.' ||
					character == '-' ||
					character == '_')
				{
					builder.Append(character);
				}
				else
				{
					builder.Append('_');
				}
			}

			return builder.ToString();
		}
	}
}