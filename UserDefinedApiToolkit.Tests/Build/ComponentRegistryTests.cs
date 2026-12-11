namespace UserDefinedApiToolkit.Tests.Build
{
	using System.Collections.Generic;

	using FluentAssertions;

	using Microsoft.OpenApi;

	using Skyline.DataMiner.Utils.UserDefinedApiToolkit.Build.OpenApi;

	[TestClass]
	public sealed class ComponentRegistryTests
	{
		private static OpenApiDocument CreateDocument()
		{
			return new OpenApiDocument
			{
				Components = new OpenApiComponents
				{
					Schemas = new Dictionary<string, IOpenApiSchema>(),
				},
			};
		}

		[TestMethod]
		public void GetOrRegisterSchema_Primitive_ReturnsInlineSchemaWithoutRegistering()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(string));

			schema.Should().BeOfType<OpenApiSchema>();
			doc.Components!.Schemas.Should().BeEmpty();
		}

		[TestMethod]
		public void GetOrRegisterSchema_ComplexType_RegistersSchemaAndReturnsReference()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(TestFiles.SampleDto));

			schema.Should().BeOfType<OpenApiSchemaReference>();
			doc.Components!.Schemas.Should().ContainKey(typeof(TestFiles.SampleDto).FullName);

			var registeredSchema = (OpenApiSchema)doc.Components!.Schemas[typeof(TestFiles.SampleDto).FullName!];
			registeredSchema.Type.Should().Be(JsonSchemaType.Object);
			registeredSchema.Properties.Should().ContainKey(nameof(TestFiles.SampleDto.Name));
			registeredSchema.Properties.Should().ContainKey(nameof(TestFiles.SampleDto.Count));
		}

		[TestMethod]
		public void GetOrRegisterSchema_Array_ReturnsArraySchemaWithItemSchema()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(int[]));

			schema.Should().BeOfType<OpenApiSchema>();
			((OpenApiSchema)schema!).Type.Should().Be(JsonSchemaType.Array);
			((OpenApiSchema)schema!).Items.Should().NotBeNull();
		}

		[TestMethod]
		public void GetOrRegisterSchema_ComplexTypeCalledTwice_RegistersOnlyOnce()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			registry.GetOrRegisterSchema(typeof(TestFiles.SampleDto));
			registry.GetOrRegisterSchema(typeof(TestFiles.SampleDto));

			doc.Components!.Schemas.Should().HaveCount(1);
		}

		[TestMethod]
		public void GetOrRegisterSchema_CollectionOfComplexType_ReturnsArraySchema()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(List<TestFiles.SampleDto>));

			schema.Should().BeOfType<OpenApiSchema>();
			((OpenApiSchema)schema!).Type.Should().Be(JsonSchemaType.Array);
			doc.Components!.Schemas.Should().ContainKey(typeof(TestFiles.SampleDto).FullName);
		}

		[TestMethod]
		public void GetOrRegisterSchema_IEnumerable_ReturnsArraySchema()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(IEnumerable<string>));

			schema.Should().BeOfType<OpenApiSchema>();
			((OpenApiSchema)schema!).Type.Should().Be(JsonSchemaType.Array);
			((OpenApiSchema)schema!).Items.Should().NotBeNull();
		}

		[TestMethod]
		public void GetOrRegisterSchema_StringKeyedDictionary_ReturnsObjectWithTypedAdditionalProperties()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(TestFiles.DictionaryResponse))
				.Should().BeOfType<OpenApiSchemaReference>().Subject;
			var registeredSchema = GetComponentSchema(doc, schema);

			var dictionarySchema = registeredSchema.Properties![nameof(TestFiles.DictionaryResponse.CategoryStats)]
				.Should().BeOfType<OpenApiSchema>().Subject;
			dictionarySchema.Type.Should().Be(JsonSchemaType.Object);
			var dictionaryValueSchema = dictionarySchema.AdditionalProperties
				.Should().BeOfType<OpenApiSchemaReference>().Subject;
			dictionaryValueSchema.Reference.Id.Should().Be(typeof(TestFiles.Product).FullName);

			var listSchema = registeredSchema.Properties![nameof(TestFiles.DictionaryResponse.Items)]
				.Should().BeOfType<OpenApiSchema>().Subject;
			listSchema.Type.Should().Be(JsonSchemaType.Array);
			var listItemSchema = listSchema.Items.Should().BeOfType<OpenApiSchemaReference>().Subject;
			listItemSchema.Reference.Id.Should().Be(typeof(TestFiles.Product).FullName);
		}

		[TestMethod]
		public void GetOrRegisterSchema_Null_ReturnsNull()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			registry.GetOrRegisterSchema(null!).Should().BeNull();
		}

		[TestMethod]
		public void GetOrRegisterSchema_CircularlyReferencedComplexTypes_RegistersBothAndDoesNotOverflow()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var schema = registry.GetOrRegisterSchema(typeof(TestFiles.Profile));

			schema.Should().BeOfType<OpenApiSchemaReference>();
			doc.Components!.Schemas.Should().ContainKey(typeof(TestFiles.Profile).FullName);
			doc.Components!.Schemas.Should().ContainKey(typeof(TestFiles.Parameter).FullName);

			var profileSchema = (OpenApiSchema)doc.Components!.Schemas[typeof(TestFiles.Profile).FullName!];
			var parametersArraySchema = (OpenApiSchema)profileSchema.Properties![nameof(TestFiles.Profile.Parameters)];
			var parameterSchema = (OpenApiSchemaReference)parametersArraySchema.Items!;
			parameterSchema.Reference.Id.Should().Be(typeof(TestFiles.Parameter).FullName);

			var registeredParameterSchema = (OpenApiSchema)doc.Components!.Schemas[typeof(TestFiles.Parameter).FullName!];
			var parentSchema = (OpenApiSchemaReference)registeredParameterSchema.Properties![nameof(TestFiles.Parameter.Parent)];
			parentSchema.Reference.Id.Should().Be(typeof(TestFiles.Profile).FullName);
		}

		[TestMethod]
		public void GetOrRegisterSchema_ClosedGenericTypes_RegistersDistinctValidComponentsWithCorrectItemTypes()
		{
			var doc = CreateDocument();
			var registry = new ComponentRegistry(doc);

			var productReference = registry.GetOrRegisterSchema(typeof(TestFiles.CollectionResponse<TestFiles.Product>))
				.Should().BeOfType<OpenApiSchemaReference>().Subject;
			var orderReference = registry.GetOrRegisterSchema(typeof(TestFiles.CollectionResponse<TestFiles.Order>))
				.Should().BeOfType<OpenApiSchemaReference>().Subject;

			productReference.Reference.Id.Should().NotBe(orderReference.Reference.Id);
			productReference.Reference.Id.Should().MatchRegex("^[a-zA-Z0-9\\.\\-_]+$");
			orderReference.Reference.Id.Should().MatchRegex("^[a-zA-Z0-9\\.\\-_]+$");
			productReference.Reference.Id.Should().Contain(typeof(TestFiles.CollectionResponse<>).FullName!.Split('`')[0]);
			orderReference.Reference.Id.Should().Contain(typeof(TestFiles.CollectionResponse<>).FullName!.Split('`')[0]);

			var productSchema = GetComponentSchema(doc, productReference);
			var productItems = GetCollectionItemsSchema(
				productSchema,
				nameof(TestFiles.CollectionResponse<TestFiles.Product>.Items));
			productItems.Reference.Id.Should().Be(typeof(TestFiles.Product).FullName);

			var orderSchema = GetComponentSchema(doc, orderReference);
			var orderItems = GetCollectionItemsSchema(
				orderSchema,
				nameof(TestFiles.CollectionResponse<TestFiles.Order>.Items));
			orderItems.Reference.Id.Should().Be(typeof(TestFiles.Order).FullName);
		}

		private static OpenApiSchema GetComponentSchema(OpenApiDocument doc, OpenApiSchemaReference reference)
		{
			var componentName = reference.Reference.Id;
			componentName.Should().NotBeNullOrEmpty();

			return doc.Components!.Schemas![componentName!].Should().BeOfType<OpenApiSchema>().Subject;
		}

		private static OpenApiSchemaReference GetCollectionItemsSchema(OpenApiSchema schema, string propertyName)
		{
			var arraySchema = schema.Properties![propertyName].Should().BeOfType<OpenApiSchema>().Subject;
			return arraySchema.Items.Should().BeOfType<OpenApiSchemaReference>().Subject;
		}
	}
}