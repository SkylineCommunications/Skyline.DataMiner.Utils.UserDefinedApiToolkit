namespace UserDefinedApiToolkit.Tests.Build.TestFiles
{
	using System.Collections.Generic;

	using Skyline.DataMiner.Utils.UserDefinedApiToolkit;

	public class CollectionResponse<T>
	{
		public IEnumerable<T> Items { get; set; } = new List<T>();

		public int Count { get; set; }
	}

	public class Product
	{
		public string Name { get; set; } = string.Empty;
	}

	public class Order
	{
		public int Number { get; set; }
	}

	[ApiController]
	[Route("v1/generic-responses")]
	public class GenericResponseController : ControllerBase
	{
		[HttpGet("products")]
		public ApiResult<CollectionResponse<Product>, string> GetProducts()
		{
			return Ok(new CollectionResponse<Product>());
		}

		[HttpGet("orders")]
		public ApiResult<CollectionResponse<Order>, string> GetOrders()
		{
			return Ok(new CollectionResponse<Order>());
		}
	}
}
