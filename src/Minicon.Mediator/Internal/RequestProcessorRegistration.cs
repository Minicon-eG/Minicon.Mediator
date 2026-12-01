using Microsoft.Extensions.DependencyInjection;

namespace Minicon.Mediator.Internal;

/// <summary>
/// Which kinds of request processors exist in a container.
/// </summary>
[Flags]
internal enum RequestProcessorKinds
{
	None = 0,
	Pre = 1,
	Post = 2,
	All = Pre | Post,
}

/// <summary>
/// Singleton telling the mediator whether any <see cref="IRequestPreProcessor{TRequest}"/> or
/// <see cref="IRequestPostProcessor{TRequest, TResponse}"/> is registered, so that <c>Send</c> only
/// resolves processors when there are some — the 0-behavior fast path stays untouched otherwise.
/// </summary>
/// <remarks>
/// The service collection is inspected on first resolution, i.e. after the container was built. That way
/// processors registered <i>after</i> <c>AddMediator</c> (typical for test setups overriding services)
/// are seen as well.
/// </remarks>
internal sealed class RequestProcessorRegistration
{
	public RequestProcessorRegistration(IServiceCollection services)
	{
		Type preProcessorOpen = typeof(IRequestPreProcessor<>);
		Type postProcessorOpen = typeof(IRequestPostProcessor<,>);
		RequestProcessorKinds kinds = RequestProcessorKinds.None;

		for (int i = 0; i < services.Count; i++)
		{
			Type serviceType = services[i].ServiceType;
			if (!serviceType.IsGenericType)
			{
				continue;
			}

			Type definition = serviceType.GetGenericTypeDefinition();
			if (definition == preProcessorOpen)
			{
				kinds |= RequestProcessorKinds.Pre;
			}
			else if (definition == postProcessorOpen)
			{
				kinds |= RequestProcessorKinds.Post;
			}
		}

		Kinds = kinds;
	}

	public RequestProcessorKinds Kinds { get; }
}
