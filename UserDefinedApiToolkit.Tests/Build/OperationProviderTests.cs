namespace UserDefinedApiToolkit.Tests.Build
{
	using System.Collections.Generic;
	using System.Net.Http;

	using FluentAssertions;

	using Microsoft.OpenApi;

	using Skyline.DataMiner.Utils.UserDefinedApiToolkit.Build;
	using Skyline.DataMiner.Utils.UserDefinedApiToolkit.Build.OpenApi;

	[TestClass]
	public sealed class OperationProviderTests
	{
		private static OperationProvider CreateProvider()
		{
			var doc = new OpenApiDocument
			{
				Components = new OpenApiComponents
				{
					Schemas = new Dictionary<string, IOpenApiSchema>(),
				},
			};

			return new OperationProvider(new ComponentRegistry(doc));
		}

		[TestMethod]
		public void TryGetOperations_HttpGetMethod_DetectsGetHttpMethodAndQueryParameter()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.GetById));

			var success = provider.TryGetOperations(unit, method!, out var httpMethod, out var operation);

			success.Should().BeTrue();
			httpMethod.Should().Be(HttpMethod.Get);
			operation.Parameters.Should().ContainSingle(p => p.Name == "id" && p.In == ParameterLocation.Query);
		}

		[TestMethod]
		public void TryGetOperations_IEnumerableQueryParameter_GeneratesArraySchema()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.GetNames));

			var success = provider.TryGetOperations(unit, method!, out _, out var operation);

			success.Should().BeTrue();
			var parameter = operation.Parameters.Should().ContainSingle(
				p => p.Name == "names" && p.In == ParameterLocation.Query).Subject;
			var schema = parameter.Schema.Should().BeOfType<OpenApiSchema>().Subject;
			schema.Type.Should().Be(JsonSchemaType.Array);
			schema.Items.Should().NotBeNull();
		}

		[TestMethod]
		public void TryGetOperations_ApiResultOfTwo_GeneratesSuccessAndErrorResponses()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.GetById));

			provider.TryGetOperations(unit, method!, out _, out var operation);

			operation.Responses.Should().ContainKey("200");
			operation.Responses.Should().ContainKey("400");
		}

		[TestMethod]
		public void TryGetOperations_FromBodyParameter_GeneratesRequestBody()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.Create));

			var success = provider.TryGetOperations(unit, method!, out var httpMethod, out var operation);

			success.Should().BeTrue();
			httpMethod.Should().Be(HttpMethod.Post);
			operation.RequestBody.Should().NotBeNull();
		}

		[TestMethod]
		public void TryGetOperations_HttpPatchMethod_DetectsPatchHttpMethod()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.Patch));

			var success = provider.TryGetOperations(unit, method!, out var httpMethod, out _);

			success.Should().BeTrue();
			httpMethod.Should().Be(new HttpMethod("PATCH"));
		}

		[TestMethod]
		public void TryGetOperations_MethodWithoutHttpAttribute_ReturnsFalse()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(object).GetMethod(nameof(ToString));

			var success = provider.TryGetOperations(unit, method!, out _, out _);

			success.Should().BeFalse();
		}

		[TestMethod]
		public void TryGetOperations_ValidMethod_AddsControllerNameAsTag()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.SampleController), null);
			var method = typeof(TestFiles.SampleController).GetMethod(nameof(TestFiles.SampleController.Delete));

			provider.TryGetOperations(unit, method!, out _, out var operation);

			operation.Tags.Should().ContainSingle();
		}

		[TestMethod]
		public void TryGetOperations_ImplicitRouteParameter_DetectsPathParameterWithoutFromRouteAttribute()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.PathVariableController), null);
			var method = typeof(TestFiles.PathVariableController).GetMethod(nameof(TestFiles.PathVariableController.GetById));

			var success = provider.TryGetOperations(unit, method!, out _, out var operation);

			success.Should().BeTrue();
			operation.Parameters.Should().ContainSingle(p => p.Name == "id" && p.In == ParameterLocation.Path);
		}

		[TestMethod]
		public void TryGetOperations_ExplicitFromRouteNameOverride_DetectsPathParameterWithPlaceholderName()
		{
			var provider = CreateProvider();
			var unit = new ControllerUnit(typeof(TestFiles.PathVariableController), null);
			var method = typeof(TestFiles.PathVariableController).GetMethod(nameof(TestFiles.PathVariableController.GetDetails));

			var success = provider.TryGetOperations(unit, method!, out _, out var operation);

			success.Should().BeTrue();
			operation.Parameters.Should().ContainSingle(p => p.Name == "id" && p.In == ParameterLocation.Path);
		}

		[TestMethod]
		public void TryGetOperations_ClosedGenericResponses_UseDistinctReferencesWithCorrectItemTypes()
		{
			var doc = new OpenApiDocument
			{
				Components = new OpenApiComponents
				{
					Schemas = new Dictionary<string, IOpenApiSchema>(),
				},
			};
			var provider = new OperationProvider(new ComponentRegistry(doc));
			var unit = new ControllerUnit(typeof(TestFiles.GenericResponseController), null);

			var productMethod = typeof(TestFiles.GenericResponseController)
				.GetMethod(nameof(TestFiles.GenericResponseController.GetProducts));
			var orderMethod = typeof(TestFiles.GenericResponseController)
				.GetMethod(nameof(TestFiles.GenericResponseController.GetOrders));

			provider.TryGetOperations(unit, productMethod!, out _, out var productOperation).Should().BeTrue();
			provider.TryGetOperations(unit, orderMethod!, out _, out var orderOperation).Should().BeTrue();

			var productReference = GetResponseSchemaReference(productOperation);
			var orderReference = GetResponseSchemaReference(orderOperation);

			productReference.Reference.Id.Should().NotBe(orderReference.Reference.Id);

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

		private static OpenApiSchemaReference GetResponseSchemaReference(OpenApiOperation operation)
		{
			var response = operation.Responses!["200"]!;
			var mediaType = response.Content!["application/json"]!;

			return mediaType.Schema
				.Should().BeOfType<OpenApiSchemaReference>().Subject;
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