using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Minicon.Mediator;

/// <summary>
/// Configuration object passed to <c>services.AddMediator(cfg =&gt; ...)</c>. Mirrors the
/// MediatR v12+ public surface used by callers (assembly registration + lifetime selection).
/// </summary>
public sealed class MediatorServiceConfiguration
{
	/// <summary>Assemblies registered for handler scanning.</summary>
	public List<Assembly> AssembliesToRegister { get; } = new();

	private ServiceLifetime _lifetime = Microsoft.Extensions.DependencyInjection.ServiceLifetime.Transient;

	/// <summary>
	/// Service lifetime applied to discovered handlers. Defaults to <see cref="ServiceLifetime.Transient"/>
	/// to match MediatR behavior.
	/// </summary>
	public ServiceLifetime Lifetime
	{
		get => _lifetime;
		set => _lifetime = value;
	}

	/// <summary>
	/// Alias for <see cref="Lifetime"/> under the name used by <c>Mediator</c> (martinothamar), so that
	/// <c>AddMediator(cfg =&gt; cfg.ServiceLifetime = ...)</c> call sites compile unchanged. Both properties
	/// read and write the same value.
	/// </summary>
	/// <remarks>
	/// The default stays <see cref="ServiceLifetime.Transient"/> (MediatR behavior) rather than
	/// <c>Mediator</c>'s <see cref="ServiceLifetime.Singleton"/> — set it explicitly if you rely on the latter.
	/// </remarks>
	public ServiceLifetime ServiceLifetime
	{
		get => _lifetime;
		set => _lifetime = value;
	}

	/// <summary>
	/// Registers handlers from the specified assembly for scanning during DI build.
	/// </summary>
	public MediatorServiceConfiguration RegisterServicesFromAssembly(Assembly assembly)
	{
		ArgumentNullException.ThrowIfNull(assembly);
		if (!AssembliesToRegister.Contains(assembly))
		{
			AssembliesToRegister.Add(assembly);
		}

		return this;
	}

	/// <summary>
	/// Registers handlers from multiple assemblies.
	/// </summary>
	public MediatorServiceConfiguration RegisterServicesFromAssemblies(params Assembly[] assemblies)
	{
		ArgumentNullException.ThrowIfNull(assemblies);
		foreach (Assembly assembly in assemblies)
		{
			RegisterServicesFromAssembly(assembly);
		}

		return this;
	}

	/// <summary>
	/// Registers handlers from the assembly that contains the supplied marker types.
	/// </summary>
	public MediatorServiceConfiguration RegisterServicesFromAssemblyContaining(params Type[] markerTypes)
	{
		ArgumentNullException.ThrowIfNull(markerTypes);
		foreach (Type type in markerTypes)
		{
			RegisterServicesFromAssembly(type.Assembly);
		}

		return this;
	}

	/// <summary>
	/// Registers handlers from the assembly that contains <typeparamref name="T"/>.
	/// </summary>
	public MediatorServiceConfiguration RegisterServicesFromAssemblyContaining<T>()
		=> RegisterServicesFromAssembly(typeof(T).Assembly);

	/// <summary>Pre-processors added explicitly via the <c>AddRequestPreProcessor</c> methods.</summary>
	public List<ServiceDescriptor> RequestPreProcessorsToRegister { get; } = new();

	/// <summary>Post-processors added explicitly via the <c>AddRequestPostProcessor</c> methods.</summary>
	public List<ServiceDescriptor> RequestPostProcessorsToRegister { get; } = new();

	/// <summary>
	/// Registers <typeparamref name="TImplementationType"/> for every closed
	/// <see cref="IRequestPreProcessor{TRequest}"/> it implements.
	/// </summary>
	public MediatorServiceConfiguration AddRequestPreProcessor<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
		=> AddRequestPreProcessor(typeof(TImplementationType), serviceLifetime);

	/// <summary>Registers a pre-processor for the given service type.</summary>
	public MediatorServiceConfiguration AddRequestPreProcessor<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
		where TImplementationType : TServiceType
		=> AddRequestPreProcessor(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

	/// <summary>Registers a pre-processor for the given service type.</summary>
	public MediatorServiceConfiguration AddRequestPreProcessor(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		ArgumentNullException.ThrowIfNull(serviceType);
		ArgumentNullException.ThrowIfNull(implementationType);
		RequestPreProcessorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
		return this;
	}

	/// <summary>
	/// Registers <paramref name="implementationType"/> for every closed
	/// <see cref="IRequestPreProcessor{TRequest}"/> it implements.
	/// </summary>
	public MediatorServiceConfiguration AddRequestPreProcessor(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		AddClosedProcessor(RequestPreProcessorsToRegister, typeof(IRequestPreProcessor<>), implementationType, serviceLifetime);
		return this;
	}

	/// <summary>
	/// Registers an open generic pre-processor (e.g. <c>typeof(LoggingPreProcessor&lt;&gt;)</c>) for all requests.
	/// </summary>
	public MediatorServiceConfiguration AddOpenRequestPreProcessor(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		AddOpenProcessor(RequestPreProcessorsToRegister, typeof(IRequestPreProcessor<>), openBehaviorType, serviceLifetime);
		return this;
	}

	/// <summary>
	/// Registers <typeparamref name="TImplementationType"/> for every closed
	/// <see cref="IRequestPostProcessor{TRequest, TResponse}"/> it implements.
	/// </summary>
	public MediatorServiceConfiguration AddRequestPostProcessor<TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
		=> AddRequestPostProcessor(typeof(TImplementationType), serviceLifetime);

	/// <summary>Registers a post-processor for the given service type.</summary>
	public MediatorServiceConfiguration AddRequestPostProcessor<TServiceType, TImplementationType>(ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
		where TImplementationType : TServiceType
		=> AddRequestPostProcessor(typeof(TServiceType), typeof(TImplementationType), serviceLifetime);

	/// <summary>Registers a post-processor for the given service type.</summary>
	public MediatorServiceConfiguration AddRequestPostProcessor(Type serviceType, Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		ArgumentNullException.ThrowIfNull(serviceType);
		ArgumentNullException.ThrowIfNull(implementationType);
		RequestPostProcessorsToRegister.Add(new ServiceDescriptor(serviceType, implementationType, serviceLifetime));
		return this;
	}

	/// <summary>
	/// Registers <paramref name="implementationType"/> for every closed
	/// <see cref="IRequestPostProcessor{TRequest, TResponse}"/> it implements.
	/// </summary>
	public MediatorServiceConfiguration AddRequestPostProcessor(Type implementationType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		AddClosedProcessor(RequestPostProcessorsToRegister, typeof(IRequestPostProcessor<,>), implementationType, serviceLifetime);
		return this;
	}

	/// <summary>
	/// Registers an open generic post-processor (e.g. <c>typeof(AuditPostProcessor&lt;,&gt;)</c>) for all requests.
	/// </summary>
	public MediatorServiceConfiguration AddOpenRequestPostProcessor(Type openBehaviorType, ServiceLifetime serviceLifetime = ServiceLifetime.Transient)
	{
		AddOpenProcessor(RequestPostProcessorsToRegister, typeof(IRequestPostProcessor<,>), openBehaviorType, serviceLifetime);
		return this;
	}

	private static void AddClosedProcessor(List<ServiceDescriptor> target, Type openInterface, Type implementationType, ServiceLifetime lifetime)
	{
		ArgumentNullException.ThrowIfNull(implementationType);

		int added = 0;
		Type[] interfaces = implementationType.GetInterfaces();
		for (int i = 0; i < interfaces.Length; i++)
		{
			Type candidate = interfaces[i];
			if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == openInterface)
			{
				target.Add(new ServiceDescriptor(candidate, implementationType, lifetime));
				added++;
			}
		}

		if (added == 0)
		{
			throw new InvalidOperationException(
				$"{implementationType.Name} must implement {openInterface.FullName}.");
		}
	}

	private static void AddOpenProcessor(List<ServiceDescriptor> target, Type openInterface, Type openBehaviorType, ServiceLifetime lifetime)
	{
		ArgumentNullException.ThrowIfNull(openBehaviorType);

		if (!openBehaviorType.IsGenericTypeDefinition)
		{
			throw new InvalidOperationException($"{openBehaviorType.Name} must be an open generic type.");
		}

		Type[] interfaces = openBehaviorType.GetInterfaces();
		for (int i = 0; i < interfaces.Length; i++)
		{
			Type candidate = interfaces[i];
			if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == openInterface)
			{
				target.Add(new ServiceDescriptor(openInterface, openBehaviorType, lifetime));
				return;
			}
		}

		throw new InvalidOperationException($"{openBehaviorType.Name} must implement {openInterface.FullName}.");
	}
}
