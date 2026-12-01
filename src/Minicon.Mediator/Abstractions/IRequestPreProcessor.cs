namespace Minicon.Mediator;

/// <summary>
/// Runs before the request handler — and before any <see cref="IPipelineBehavior{TRequest, TResponse}"/> —
/// for every request of type <typeparamref name="TRequest"/>. Mirrors MediatR's
/// <c>MediatR.Pipeline.IRequestPreProcessor&lt;TRequest&gt;</c>.
/// </summary>
/// <remarks>
/// Closed implementations are picked up by the assembly scan. Open generic ones are registered with
/// <see cref="MediatorServiceConfiguration.AddOpenRequestPreProcessor"/> or directly on the service
/// collection (<c>services.AddTransient(typeof(IRequestPreProcessor&lt;&gt;), typeof(…&lt;&gt;))</c>), also after
/// <c>AddMediator</c>. Multiple pre-processors run sequentially in registration order.
/// </remarks>
/// <typeparam name="TRequest">The request type.</typeparam>
public interface IRequestPreProcessor<in TRequest>
	where TRequest : notnull
{
	/// <summary>
	/// Processes the request before it is handled.
	/// </summary>
	/// <param name="request">The incoming request.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task Process(TRequest request, CancellationToken cancellationToken);
}
