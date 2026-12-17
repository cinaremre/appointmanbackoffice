using Rezervise.Application.Common.Behaviors;
using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Services;
using Rezervise.Domain.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Rezervise.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            // MediatR
            services.AddScoped<Rezervise.Application.Features.Capacity.CapacityScope>();
            services.AddScoped<Rezervise.Application.Features.Capacity.WaitlistSweep>();
            services.AddScoped<Rezervise.Application.Features.Capacity.Rebooking>();
            services.AddScoped<Rezervise.Application.Features.Capacity.ReengagementSweep>();
            services.AddScoped<Rezervise.Application.Features.Capacity.BookingCapacity>();
            services.AddScoped<Rezervise.Application.Features.Capacity.PublicAvailability>();
            services.AddMediatR(cfg =>
            {
                cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(FeatureGateBehavior<,>));
                cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(CapacityAuditBehavior<,>));
            });

            // FluentValidation
            services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

            // TokenService
            services.AddScoped<ITokenService, TokenService>();

            // Domain event'leri kalıcı kayıt sonrası MediatR ile yayınlar.
            services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
            // Yinelenen event'lerin yan etki üretmesini engelleyen süreç genelinde tek kayıt.
            services.AddSingleton<EventSideEffectDeduplicator>();

            // Business metrics: a single singleton owns the Meter and its instruments.
            services.AddSingleton<RezerviseMetrics>();

            return services;
        }
    }
}