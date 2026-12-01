using Microsoft.Extensions.DependencyInjection;

namespace Minicon.Mediator.Internal;

/// <summary>
/// Concrete request wrapper. Resolves the handler and any pipeline behaviors from the
/// scoped <see cref="IServiceProvider"/>, then walks the pipeline using a stack-frame-per-stage
/// recursion. No LINQ, no <c>.Reverse().Aggregate()</c>, no <c>Task.ContinueWith</c>.
/// </summary>
/// <typeparam name="TRequest">Concrete request type.</typeparam>
/// <typeparam name="TResponse">Response type.</typeparam>
internal sealed class RequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
	where TRequest : IRequest<TResponse>
{
	public override Task<TResponse> Handle(IRequest<TResponse> request, IServiceProvider serviceProvider, RequestProcessorKinds processors, CancellationToken cancellationToken)
	{
		TRequest typedRequest = (TRequest)request;
		IRequestHandler<TRequest, TResponse> handler = serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

		// Materialize behaviors once. DI typically returns an array already; the cast keeps allocations
		// minimal in the common case without forcing an extra .ToArray() in the rare non-array case.
		IEnumerable<IPipelineBehavior<TRequest, TResponse>> behaviors = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();
		IPipelineBehavior<TRequest, TResponse>[] behaviorArray = behaviors as IPipelineBehavior<TRequest, TResponse>[]
			?? ToArray(behaviors);

		if (processors != RequestProcessorKinds.None)
		{
			// Only taken when the container has pre-/post-processors at all (see RequestProcessorRegistration).
			return HandleWithProcessors(behaviorArray, typedRequest, handler, serviceProvider, processors, cancellationToken);
		}

		if (behaviorArray.Length == 0)
		{
			// Hot path: skip pipeline construction entirely.
			return handler.Handle(typedRequest, cancellationToken).AsTask();
		}

		return ExecutePipeline(behaviorArray, 0, typedRequest, handler, cancellationToken);
	}

	public override async Task<object?> Handle(object request, IServiceProvider serviceProvider, RequestProcessorKinds processors, CancellationToken cancellationToken)
	{
		TResponse response = await Handle((IRequest<TResponse>)request, serviceProvider, processors, cancellationToken).ConfigureAwait(false);
		return response;
	}

	/// <summary>
	/// Pre-processors → behaviors → handler → post-processors. Same order as MediatR, where the
	/// processor behaviors are registered before (i.e. outside of) all user behaviors.
	/// Post-processors only run when the pipeline completed without throwing.
	/// </summary>
	private static async Task<TResponse> HandleWithProcessors(
		IPipelineBehavior<TRequest, TResponse>[] behaviors,
		TRequest request,
		IRequestHandler<TRequest, TResponse> handler,
		IServiceProvider serviceProvider,
		RequestProcessorKinds processors,
		CancellationToken cancellationToken)
	{
		if ((processors & RequestProcessorKinds.Pre) != 0)
		{
			IEnumerable<IRequestPreProcessor<TRequest>> resolved = serviceProvider.GetServices<IRequestPreProcessor<TRequest>>();
			IRequestPreProcessor<TRequest>[] preProcessors = resolved as IRequestPreProcessor<TRequest>[] ?? ToArray(resolved);
			for (int i = 0; i < preProcessors.Length; i++)
			{
				await preProcessors[i].Process(request, cancellationToken).ConfigureAwait(false);
			}
		}

		TResponse response = behaviors.Length == 0
			? await handler.Handle(request, cancellationToken).ConfigureAwait(false)
			: await ExecutePipeline(behaviors, 0, request, handler, cancellationToken).ConfigureAwait(false);

		if ((processors & RequestProcessorKinds.Post) != 0)
		{
			IEnumerable<IRequestPostProcessor<TRequest, TResponse>> resolved = serviceProvider.GetServices<IRequestPostProcessor<TRequest, TResponse>>();
			IRequestPostProcessor<TRequest, TResponse>[] postProcessors = resolved as IRequestPostProcessor<TRequest, TResponse>[] ?? ToArray(resolved);
			for (int i = 0; i < postProcessors.Length; i++)
			{
				await postProcessors[i].Process(request, response, cancellationToken).ConfigureAwait(false);
			}
		}

		return response;
	}

	private static Task<TResponse> ExecutePipeline(
		IPipelineBehavior<TRequest, TResponse>[] behaviors,
		int index,
		TRequest request,
		IRequestHandler<TRequest, TResponse> handler,
		CancellationToken cancellationToken)
	{
		if (index >= behaviors.Length)
		{
			// The pipeline itself is Task-based (RequestHandlerDelegate<TResponse>), so the handler's
			// ValueTask is converted once here, at the innermost stage.
			return handler.Handle(request, cancellationToken).AsTask();
		}

		// Capture the next stage as a delegate. The behavior may forward its own cancellation token.
		IPipelineBehavior<TRequest, TResponse> behavior = behaviors[index];
		int nextIndex = index + 1;
		Task<TResponse> Next(CancellationToken ct) => ExecutePipeline(behaviors, nextIndex, request, handler, ct);
		return behavior.Handle(request, Next, cancellationToken);
	}

	private static T[] ToArray<T>(IEnumerable<T> items)
	{
		// ICollection fast-path keeps us off LINQ.
		if (items is ICollection<T> collection)
		{
			T[] array = new T[collection.Count];
			collection.CopyTo(array, 0);
			return array;
		}

		List<T> list = new();
		foreach (T item in items)
		{
			list.Add(item);
		}

		return list.ToArray();
	}
}
