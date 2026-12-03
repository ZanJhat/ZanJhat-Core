// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Lớp dựng nút lệnh cơ sở (<c>ArgumentBuilder&lt;S, T&gt;</c> của Brigadier 1.3.11).
    /// </summary>
    public abstract class ArgumentBuilder<TSource, TBuilder>
        where TBuilder : ArgumentBuilder<TSource, TBuilder>
    {
        private readonly RootCommandNode<TSource> m_arguments = new RootCommandNode<TSource>();

        public CommandDelegate<TSource> Command { get; private set; }
        public Predicate<TSource> Requirement { get; private set; } = _ => true;
        public CommandNode<TSource> RedirectTarget { get; private set; }
        public RedirectModifier<TSource> RedirectModifier { get; private set; }
        public bool Forks { get; private set; }
        public string Description { get; private set; }

        public ICollection<CommandNode<TSource>> Arguments => m_arguments.Children;
        protected abstract TBuilder This { get; }

        public TBuilder Then<TOther>(ArgumentBuilder<TSource, TOther> argument)
            where TOther : ArgumentBuilder<TSource, TOther>
        {
            if (RedirectTarget != null)
                throw new InvalidOperationException("Cannot add children to a redirected node.");

            m_arguments.AddChild(argument.Build());
            return This;
        }

        public TBuilder Then(CommandNode<TSource> argument)
        {
            if (RedirectTarget != null)
                throw new InvalidOperationException("Cannot add children to a redirected node.");

            m_arguments.AddChild(argument);
            return This;
        }

        public TBuilder Executes(CommandDelegate<TSource> command)
        {
            Command = command;
            return This;
        }

        public TBuilder Requires(Predicate<TSource> requirement)
        {
            Requirement = requirement;
            return This;
        }

        public TBuilder WithDescription(string description)
        {
            Description = description;
            return This;
        }

        public TBuilder Redirect(CommandNode<TSource> target) =>
            Forward(target, null, false);

        public TBuilder Redirect(CommandNode<TSource> target, SingleRedirectModifier<TSource> modifier) =>
            Forward(target, modifier == null ? (RedirectModifier<TSource>)null : ctx => new[] { modifier(ctx) }, false);

        public TBuilder Fork(CommandNode<TSource> target, RedirectModifier<TSource> modifier) =>
            Forward(target, modifier, true);

        public TBuilder Forward(CommandNode<TSource> target, RedirectModifier<TSource> modifier, bool fork)
        {
            if (m_arguments.Children.Any())
                throw new InvalidOperationException("Cannot forward a node with children.");

            RedirectTarget = target;
            RedirectModifier = modifier;
            Forks = fork;
            return This;
        }

        public abstract CommandNode<TSource> Build();
    }

    public sealed class LiteralArgumentBuilder<TSource> : ArgumentBuilder<TSource, LiteralArgumentBuilder<TSource>>
    {
        public string Literal { get; }
        protected override LiteralArgumentBuilder<TSource> This => this;

        private LiteralArgumentBuilder(string literal) => Literal = literal;

        public static LiteralArgumentBuilder<TSource> Create(string name) => new LiteralArgumentBuilder<TSource>(name);

        public override CommandNode<TSource> Build()
        {
            LiteralCommandNode<TSource> result = new LiteralCommandNode<TSource>(
                Literal, Command, Requirement, RedirectTarget, RedirectModifier, Forks, Description);
            foreach (CommandNode<TSource> arg in Arguments)
                result.AddChild(arg);
            return result;
        }
    }

    public sealed class RequiredArgumentBuilder<TSource, T> : ArgumentBuilder<TSource, RequiredArgumentBuilder<TSource, T>>
    {
        public string Name { get; }
        public IArgumentType<T> Type { get; }
        public SuggestionProvider<TSource> SuggestionsProvider { get; private set; }

        protected override RequiredArgumentBuilder<TSource, T> This => this;

        private RequiredArgumentBuilder(string name, IArgumentType<T> type)
        {
            Name = name;
            Type = type;
        }

        public static RequiredArgumentBuilder<TSource, T> Create(string name, IArgumentType<T> type) =>
            new RequiredArgumentBuilder<TSource, T>(name, type);

        public RequiredArgumentBuilder<TSource, T> Suggests(SuggestionProvider<TSource> provider)
        {
            SuggestionsProvider = provider;
            return this;
        }

        public override CommandNode<TSource> Build()
        {
            ArgumentCommandNode<TSource, T> result = new ArgumentCommandNode<TSource, T>(
                Name, Type, Command, Requirement, RedirectTarget, RedirectModifier, Forks, SuggestionsProvider, Description);
            foreach (CommandNode<TSource> arg in Arguments)
                result.AddChild(arg);
            return result;
        }
    }
}
