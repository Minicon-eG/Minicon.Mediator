namespace Minicon.Mediator;

/// <summary>
/// Runs after the request handler — and after every <see cref="IPipelineBehavior{TRequest, TResponse}"/>
/// has returned — for every successfully handled request of type <typeparamref name="TRequest"/>.
/// Mirrors MediatR's <c>MediatR.Pipeline.IRequestPostProcessor&lt;TRequest, TResponse&gt;</c>.
/// </summary>
/// <remarks>
/// Not invoked when the handler or a behavior throws. Closed implementations are picked up by the
/// assembly scan. Open generic ones are registered with
/// <see cref="MediatorServiceConfiguration.AddOpenRequestPostProcessor"/> or directly on the service
/// collection (<c>services.AddTransient(typeof(IRequestPostProcessor&lt;,&gt;), typeof(…&lt;,&gt;))</c>), also after
/// <c>AddMediator</c>. Multiple post-processors run sequentially in registration order.
/// </remarks>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IRequestPostProcessor<in TRequest, in TResponse>
	where TRequest : notnull
{
	/// <summary>
	/// Processes the request and the response the handler produced.
	/// </summary>
	/// <param name="request">The handled request.</param>
	/// <param name="response">The response returned by the pipeline.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task Process(TRequest request, TResponse response, CancellationToken cancellationToken);
}
