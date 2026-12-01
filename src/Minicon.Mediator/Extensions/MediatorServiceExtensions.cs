using System.Reflection;
using System.Runtime.CompilerServices;
using Minicon.Mediator;
using Minicon.Mediator.Internal;

// Match MediatR's namespace placement so existing call sites (`services.AddMediator(...)`) compile
// without adding new using directives.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI extensions registering the mediator and scanning assemblies for handlers.
/// </summary>
public static class MediatorServiceExtensions
{
	/// <summary>
	/// Registers the mediator and scans the calling assembly for
	/// <see cref="IRequestHandler{TRequest,TResponse}"/>, <see cref="IStreamRequestHandler{TRequest,TResponse}"/>
	/// <see cref="INotificationHandler{TNotification}"/>, <see cref="IRequestPreProcessor{TRequest}"/> and
	/// <see cref="IRequestPostProcessor{TRequest,TResponse}"/> implementations.
	/// </summary>
	/// <remarks>
	/// Matches the argument-less <c>services.AddMediator()</c> of <c>Mediator</c> (martinothamar). Handlers
	/// living in other assemblies are not discovered — use the
	/// <see cref="AddMediator(IServiceCollection, Action{MediatorServiceConfiguration})"/> overload and
	/// <see cref="MediatorServiceConfiguration.RegisterServicesFromAssembly"/> for those.
	/// </remarks>
	[MethodImpl(MethodImplOptions.NoInlining)]
	public static IServiceCollection AddMediator(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		MediatorServiceConfiguration configuration = new();
		// NoInlining above keeps this frame intact, so the caller is the assembly that called AddMediator.
		configuration.RegisterServicesFromAssembly(Assembly.GetCallingAssembly());

		return AddMediatorCore(services, configuration);
	}

	/// <summary>
	/// Registers the mediator and scans configured assemblies for
	/// <see cref="IRequestHandler{TRequest,TResponse}"/>, <see cref="IStreamRequestHandler{TRequest,TResponse}"/>
	/// <see cref="INotificationHandler{TNotification}"/>, <see cref="IRequestPreProcessor{TRequest}"/> and
	/// <see cref="IRequestPostProcessor{TRequest,TResponse}"/> implementations.
	/// </summary>
	/// <remarks>
	/// If <paramref name="configure"/> registers no assembly at all, the calling assembly is scanned. That
	/// keeps <c>AddMediator(cfg =&gt; cfg.ServiceLifetime = …)</c> — the shape used with <c>Mediator</c>
	/// (martinothamar), where the source generator supplies the handlers — from silently registering nothing.
	/// </remarks>
	[MethodImpl(MethodImplOptions.NoInlining)]
	public static IServiceCollection AddMediator(this IServiceCollection services, Action<MediatorServiceConfiguration> configure)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);

		MediatorServiceConfiguration configuration = new();
		configure(configuration);

		if (configuration.AssembliesToRegister.Count == 0)
		{
			// Resolved lazily so that call sites naming their assemblies explicitly never touch
			// GetCallingAssembly (unsupported under NativeAOT). NoInlining keeps this frame intact.
			configuration.RegisterServicesFromAssembly(Assembly.GetCallingAssembly());
		}

		return AddMediatorCore(services, configuration);
	}

	private static IServiceCollection AddMediatorCore(IServiceCollection services, MediatorServiceConfiguration configuration)
	{
		// Mediator is scoped: the scoped service provider is used to resolve handlers,
		// so request-scoped state in handlers/behaviors works the way callers expect.
		services.TryAddScoped<IMediator, Mediator>();
		services.TryAddScoped<ISender>(sp => sp.GetRequiredService<IMediator>());
		services.TryAddScoped<IPublisher>(sp => sp.GetRequiredService<IMediator>());

		if (!ContainsService<RequestProcessorRegistration>(services))
		{
			// The factory looks at the collection only when first resolved — i.e. after the container was
			// built — so processors registered after AddMediator are seen too.
			services.AddSingleton(_ => new RequestProcessorRegistration(services));
		}

		AddRange(services, configuration.RequestPreProcessorsToRegister);
		AddRange(services, configuration.RequestPostProcessorsToRegister);

		List<Assembly> assemblies = configuration.AssembliesToRegister;
		for (int i = 0; i < assemblies.Count; i++)
		{
			RegisterHandlersFromAssembly(services, assemblies[i], configuration.Lifetime);
		}

		return services;
	}

	private static void RegisterHandlersFromAssembly(IServiceCollection services, Assembly assembly, ServiceLifetime lifetime)
	{
		Type[] types;
		try
		{
			types = assembly.GetTypes();
		}
		catch (ReflectionTypeLoadException ex)
		{
			// Tolerate dynamic/missing types in test contexts the same way MediatR does.
			types = Array.FindAll(ex.Types, static t => t is not null)!;
		}

		Type requestHandlerOpen = typeof(IRequestHandler<,>);
		Type notificationHandlerOpen = typeof(INotificationHandler<>);
		Type streamRequestHandlerOpen = typeof(IStreamRequestHandler<,>);
		Type preProcessorOpen = typeof(IRequestPreProcessor<>);
		Type postProcessorOpen = typeof(IRequestPostProcessor<,>);

		for (int i = 0; i < types.Length; i++)
		{
			Type type = types[i];
			if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition || !type.IsClass)
			{
				continue;
			}

			Type[] interfaces = type.GetInterfaces();
			for (int j = 0; j < interfaces.Length; j++)
			{
				Type @interface = interfaces[j];
				if (!@interface.IsGenericType)
				{
					continue;
				}

				Type definition = @interface.GetGenericTypeDefinition();
				if (definition == requestHandlerOpen || definition == notificationHandlerOpen || definition == streamRequestHandlerOpen
					|| definition == preProcessorOpen || definition == postProcessorOpen)
				{
					services.Add(new ServiceDescriptor(@interface, type, lifetime));
				}
			}
		}
	}

	private static void AddRange(IServiceCollection services, List<ServiceDescriptor> descriptors)
	{
		for (int i = 0; i < descriptors.Count; i++)
		{
			services.Add(descriptors[i]);
		}
	}

	private static bool ContainsService<TService>(IServiceCollection services)
		where TService : class
	{
		for (int i = 0; i < services.Count; i++)
		{
			if (services[i].ServiceType == typeof(TService))
			{
				return true;
			}
		}

		return false;
	}

	private static void TryAddScoped<TService, TImplementation>(this IServiceCollection services)
		where TService : class
		where TImplementation : class, TService
	{
		if (!ContainsService<TService>(services))
		{
			services.AddScoped<TService, TImplementation>();
		}
	}

	private static void TryAddScoped<TService>(this IServiceCollection services, Func<IServiceProvider, TService> factory)
		where TService : class
	{
		if (!ContainsService<TService>(services))
		{
			services.AddScoped(factory);
		}
	}
}
