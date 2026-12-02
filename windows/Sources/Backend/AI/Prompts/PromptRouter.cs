using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.AI.Prompts;

/// <summary>Determines target surface, conversion technique, and selective persona framing from context and input.</summary>
// macOS: PromptRouter
public static partial class PromptRouter
{
    // macOS: PromptRouter.detectExplicitRoleRequest prefixStart = max(0, match.range.location - 28)
    private const int ExplicitRolePrefixWindowUtf16 = 28;

    // macOS: PromptRouter.detectDeepContextualEngineering wordCount >= 7
    private const int MinDeepEngineeringWords = 7;

    // macOS: PromptRouter.detectDeepContextualEngineering wordCount >= 10
    private const int SingleDeepHitMinWords = 10;

    // macOS: PromptRouter.detectDeepContextualEngineering specHits >= 3
    private const int SpecEngineeringMinHits = 3;

    // macOS: PromptRouter.detectDeepContextualEngineering wordCount >= 22
    private const int SpecEngineeringMinWords = 22;

    // macOS: PromptRouter.detectDeepContextualEngineering selectedText.count >= 120
    private const int IdeSelectionMinChars = 120;

    // macOS: PromptRouter.detectDeepContextualEngineering specHits >= 2
    private const int IdeSelectionMinSpecHits = 2;

    // macOS: PromptRouter.detectDeepContextualEngineering wordCount >= 18
    private const int IdeSelectionMinWords = 18;

    // macOS: PromptRouter.assessRoutingNeed wordCount <= 22
    private const int ShortQuestionMaxWords = 22;

    // macOS: PromptRouter.assessRoutingNeed wordCount <= 20
    private const int ConciseQueryMaxWords = 20;

    // macOS: PromptRouter.assessRoutingNeed dur <= 4.0
    private const double ConciseAudioMaxSeconds = 4.0;

    // macOS: PromptRouter.assessRoutingNeed wordCount >= 20
    private const int GeneralDeepMinWords = 20;

    // ICU \b treats Unicode letters, marks (\p{M}), digits, connectors, ZWNJ, and ZWJ as word characters.
    private const string IcuWordBoundaryStart = @"(?<![\w\p{M}\u200C\u200D])";
    private const string IcuWordBoundaryEnd = @"(?![\w\p{M}\u200C\u200D])";

    private static readonly string[] ExplicitRolePrefilterKeywords =
    [
        " as ",
        "perspective",
        "persona",
        "role",
        "viewpoint",
        "pretend",
    ];

    private static readonly string[] NegatedRoleCues =
    [
        "don't ",
        "do not ",
        "never ",
        "without ",
        "omit ",
        "no role",
        "avoid ",
        "not ",
    ];

    private static readonly string[] QuestionPrefixes =
    [
        "what ",
        "where ",
        "why ",
        "how ",
        "is ",
        "does ",
        "can ",
    ];

    /// <summary>Maps an <see cref="ActiveAppContext"/> to its target <see cref="PromptSurfaceRoute"/>.</summary>
    public static PromptSurfaceRoute SurfaceRouteFrom(ActiveAppContext? appContext) =>
        PromptSurfaceRouteExtensions.FromAppContext(appContext);

    /// <summary>Returns whether <paramref name="text"/> contains a non-negated explicit role or perspective request.</summary>
    // macOS: PromptRouter.detectExplicitRoleRequest
    public static bool DetectExplicitRoleRequest(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        string lower = trimmed.ToLowerInvariant();
        if (!ContainsAnyOrdinal(lower, ExplicitRolePrefilterKeywords))
        {
            return false;
        }

        string folded = FoldIcuLongS(trimmed);
        (Regex Regex, string Input)[] regexes =
        [
            (ExplicitRoleMainRegex(), folded),
            (ExplicitRoleNamedPersonRegex(), trimmed),
            (ExplicitRolePerspectiveRegex(), folded),
        ];

        for (int r = 0; r < regexes.Length; r++)
        {
            (Regex regex, string input) = regexes[r];
            foreach (Match match in regex.Matches(input))
            {
                int prefixStart = Math.Max(0, match.Index - ExplicitRolePrefixWindowUtf16);
                string prefix = trimmed[prefixStart..match.Index].ToLowerInvariant();
                if (!ContainsAnyOrdinal(prefix, NegatedRoleCues))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="text"/> and <paramref name="appContext"/> require deep engineering framing.</summary>
    // macOS: PromptRouter.detectDeepContextualEngineering
    public static bool DetectDeepContextualEngineering(string? text, ActiveAppContext? appContext = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        int wordCount = PromptTextMetrics.CountWords(trimmed);
        if (wordCount < MinDeepEngineeringWords)
        {
            return false;
        }

        string folded = FoldIcuLongS(trimmed);
        int deepHits = DeepEngineeringRegex().Count(folded);
        if (deepHits >= 1 && (wordCount >= SingleDeepHitMinWords || deepHits >= 2))
        {
            return true;
        }

        int specHits = SpecEngineeringRegex().Count(folded);
        if (specHits >= SpecEngineeringMinHits && wordCount >= SpecEngineeringMinWords)
        {
            return true;
        }

        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        PromptSurfaceRoute surface = SurfaceRouteFrom(effectiveContext);
        if (surface == PromptSurfaceRoute.AiAndIde
            && PromptTextMetrics.CountGraphemeClusters(effectiveContext.SelectedText.Trim()) >= IdeSelectionMinChars
            && specHits >= IdeSelectionMinSpecHits
            && wordCount >= IdeSelectionMinWords)
        {
            return true;
        }

        return false;
    }

    /// <summary>Selects the surface route, conversion technique, and role policy for dictation or text transformation.</summary>
    // macOS: PromptRouter.assessRoutingNeed
    public static PromptRoutingDecision AssessRoutingNeed(
        string? sourceText = null,
        ActiveAppContext? appContext = null,
        OutputMode mode = OutputMode.SmartContextual,
        bool enableDynamicPersona = true,
        double? audioDurationSeconds = null)
    {
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        PromptSurfaceRoute surfaceRoute = SurfaceRouteFrom(effectiveContext);
        string? trimmed = sourceText?.Trim();
        bool hasText = !string.IsNullOrEmpty(trimmed);

        if (mode == OutputMode.Direct)
        {
            return new PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: ConversionTechnique.Verbatim,
                rolePolicy: RoleFramingPolicy.Omit,
                hasExplicitRoleRequest: false,
                needsDeepContextualEngineering: false,
                isSimpleOrConciseQuery: true,
                reason: "Direct mode bypasses rewriting and role framing.");
        }

        bool explicitRole = hasText && DetectExplicitRoleRequest(trimmed);
        bool deepEng = hasText && DetectDeepContextualEngineering(trimmed, effectiveContext);
        int wordCount = hasText ? PromptTextMetrics.CountWords(trimmed!) : 0;
        string lower = trimmed?.ToLowerInvariant() ?? string.Empty;
        bool isShortQuestion = hasText && wordCount <= ShortQuestionMaxWords && IsQuestionText(lower);

        bool isSimpleOrConcise = hasText
            ? !explicitRole && !deepEng && (wordCount <= ConciseQueryMaxWords || isShortQuestion || surfaceRoute == PromptSurfaceRoute.Messaging)
            : audioDurationSeconds is double dur && dur <= ConciseAudioMaxSeconds;

        if (mode != OutputMode.SmartContextual)
        {
            RoleFramingPolicy namedRolePolicy = ResolveNamedModeRolePolicy(
                mode,
                enableDynamicPersona,
                hasText,
                explicitRole,
                deepEng);

            return new PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: ConversionTechnique.NamedStyle,
                rolePolicy: namedRolePolicy,
                hasExplicitRoleRequest: explicitRole,
                needsDeepContextualEngineering: deepEng,
                isSimpleOrConciseQuery: isSimpleOrConcise,
                reason: $"Named mode '{mode.ToRawValue()}' with selective role policy '{namedRolePolicy.ToRawValue()}'.");
        }

        if (hasText)
        {
            return AssessSmartTextRouting(
                surfaceRoute,
                enableDynamicPersona,
                explicitRole,
                deepEng,
                wordCount,
                isSimpleOrConcise);
        }

        return AssessSmartAudioRouting(
            surfaceRoute,
            enableDynamicPersona,
            audioDurationSeconds,
            isSimpleOrConcise);
    }

    private static RoleFramingPolicy ResolveNamedModeRolePolicy(
        OutputMode mode,
        bool enableDynamicPersona,
        bool hasText,
        bool explicitRole,
        bool deepEng)
    {
        if (!enableDynamicPersona)
        {
            return RoleFramingPolicy.Omit;
        }

        if (mode == OutputMode.StructuredPrompt)
        {
            if (!hasText)
            {
                return RoleFramingPolicy.Selective;
            }

            return explicitRole ? RoleFramingPolicy.RequiredExplicit
                : deepEng ? RoleFramingPolicy.Selective
                : RoleFramingPolicy.Omit;
        }

        if (mode == OutputMode.Formal)
        {
            if (!hasText)
            {
                return RoleFramingPolicy.ExplicitOnly;
            }

            return explicitRole ? RoleFramingPolicy.RequiredExplicit : RoleFramingPolicy.Omit;
        }

        return explicitRole && hasText ? RoleFramingPolicy.RequiredExplicit : RoleFramingPolicy.Omit;
    }

    private static PromptRoutingDecision AssessSmartTextRouting(
        PromptSurfaceRoute surfaceRoute,
        bool enableDynamicPersona,
        bool explicitRole,
        bool deepEng,
        int wordCount,
        bool isSimpleOrConcise)
    {
        RoleFramingPolicy rolePolicy;
        if (!enableDynamicPersona)
        {
            rolePolicy = RoleFramingPolicy.Omit;
        }
        else if (explicitRole)
        {
            rolePolicy = RoleFramingPolicy.RequiredExplicit;
        }
        else if ((surfaceRoute == PromptSurfaceRoute.AiAndIde && deepEng)
            || (surfaceRoute == PromptSurfaceRoute.General && deepEng && wordCount >= GeneralDeepMinWords))
        {
            rolePolicy = RoleFramingPolicy.Selective;
        }
        else
        {
            rolePolicy = RoleFramingPolicy.Omit;
        }

        ConversionTechnique technique = (explicitRole || deepEng) ? ConversionTechnique.SpecialistStructured
            : surfaceRoute == PromptSurfaceRoute.Messaging ? ConversionTechnique.Conversational
            : surfaceRoute == PromptSurfaceRoute.Email ? ConversionTechnique.ExecutiveEmail
            : isSimpleOrConcise ? ConversionTechnique.ConciseDirect
            : surfaceRoute == PromptSurfaceRoute.NotesAndDocs ? ConversionTechnique.StructuredNotes
            : surfaceRoute == PromptSurfaceRoute.AiAndIde ? ConversionTechnique.FocusedStructured
            : ConversionTechnique.ConciseDirect;

        return new PromptRoutingDecision(
            surfaceRoute: surfaceRoute,
            technique: technique,
            rolePolicy: rolePolicy,
            hasExplicitRoleRequest: explicitRole,
            needsDeepContextualEngineering: deepEng,
            isSimpleOrConciseQuery: isSimpleOrConcise,
            reason: $"Text pre-routed to '{technique.ToRawValue()}' on '{surfaceRoute.ToRawValue()}' with role policy '{rolePolicy.ToRawValue()}'.");
    }

    private static PromptRoutingDecision AssessSmartAudioRouting(
        PromptSurfaceRoute surfaceRoute,
        bool enableDynamicPersona,
        double? audioDurationSeconds,
        bool isSimpleOrConcise)
    {
        RoleFramingPolicy rolePolicy;
        if (!enableDynamicPersona || surfaceRoute == PromptSurfaceRoute.Messaging)
        {
            rolePolicy = RoleFramingPolicy.Omit;
        }
        else if (surfaceRoute is PromptSurfaceRoute.Email or PromptSurfaceRoute.NotesAndDocs)
        {
            rolePolicy = RoleFramingPolicy.ExplicitOnly;
        }
        else if (surfaceRoute == PromptSurfaceRoute.General && audioDurationSeconds is double dur && dur <= ConciseAudioMaxSeconds)
        {
            rolePolicy = RoleFramingPolicy.ExplicitOnly;
        }
        else
        {
            rolePolicy = RoleFramingPolicy.Selective;
        }

        ConversionTechnique technique = surfaceRoute switch
        {
            PromptSurfaceRoute.Messaging => ConversionTechnique.Conversational,
            PromptSurfaceRoute.Email => ConversionTechnique.ExecutiveEmail,
            PromptSurfaceRoute.NotesAndDocs => ConversionTechnique.StructuredNotes,
            PromptSurfaceRoute.AiAndIde => isSimpleOrConcise ? ConversionTechnique.ConciseDirect : ConversionTechnique.FocusedStructured,
            _ => isSimpleOrConcise ? ConversionTechnique.ConciseDirect : ConversionTechnique.Conversational,
        };

        return new PromptRoutingDecision(
            surfaceRoute: surfaceRoute,
            technique: technique,
            rolePolicy: rolePolicy,
            hasExplicitRoleRequest: false,
            needsDeepContextualEngineering: false,
            isSimpleOrConciseQuery: isSimpleOrConcise,
            reason: $"Audio surface-routed to '{surfaceRoute.ToRawValue()}' with role policy '{rolePolicy.ToRawValue()}'.");
    }

    private static bool IsQuestionText(string lower)
    {
        if (lower.EndsWith('?'))
        {
            return true;
        }

        for (int i = 0; i < QuestionPrefixes.Length; i++)
        {
            if (lower.StartsWith(QuestionPrefixes[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string FoldIcuLongS(string text) =>
        // Swift ICU .caseInsensitive folds U+017F (long s) to 's', whereas .NET Regex CultureInvariant does not.
        text.Contains('\u017F', StringComparison.Ordinal) ? text.Replace('\u017F', 's') : text;

    private static bool ContainsAnyOrdinal(string haystack, string[] needles)
    {
        for (int i = 0; i < needles.Length; i++)
        {
            if (haystack.Contains(needles[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(
        IcuWordBoundaryStart
        + @"(?:work|act|behave|think|reason|respond|reply|write|draft|review|audit|evaluate|design|analyze|analyse|speak)\s+as\s+"
        + @"(?:this\s+(?:user|person|engineer|pm|founder|customer|client|reviewer|author)" + IcuWordBoundaryEnd
        + @"|the\s+(?:user|customer|client|pm|product\s+manager|engineering\s+manager|manager|owner|author|reviewer|architect|auditor|founder|lead)" + IcuWordBoundaryEnd
        + @"|(?:staff|senior|principal|lead|chief|security|privacy|product|engineering|backend|frontend|ios|macos|android|qa|devops|cloud|database|distributed|systems?|ai|ml|ux|legal|financial)" + IcuWordBoundaryEnd
        + @"|(?:a|an)\s+(?!(?:list|bullet|bullets|email|mail|message|note|notes|summary|paragraph|prompt|spec|json|markdown|table|checklist|question|command|sentence|example|test|mock|fallback|bridge|proxy|service|helper|wrapper|alternative|reminder|update)" + IcuWordBoundaryEnd + @")[a-z]{2,}(?:\s+[a-z]{2,}){0,2})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitRoleMainRegex();

    [GeneratedRegex(
        IcuWordBoundaryStart
        + @"(?:work|act|think|reply|write|review)\s+as\s+[A-Z][a-z]{1,20}(?:\s+[A-Z][a-z]{1,20})?"
        + IcuWordBoundaryEnd,
        RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitRoleNamedPersonRegex();

    [GeneratedRegex(
        IcuWordBoundaryStart
        + @"(?:from\s+(?:this|the)\s+(?:user|customer|client|pm|architect|reviewer|auditor|security)(?:'s)?\s+perspective|adopt\s+(?:the\s+|a\s+)?(?:persona|role|perspective|viewpoint)\s+of|in\s+the\s+(?:persona|role)\s+of|pretend\s+(?:to\s+be|you\s+are))"
        + IcuWordBoundaryEnd,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitRolePerspectiveRegex();

    [GeneratedRegex(
        IcuWordBoundaryStart
        + @"(?:architect(?:ure|ural)?|system\s+design|multi[- ]tenant|zero[- ]trust|threat\s+model|security\s+audit|pen(?:etration)?\s+test|vulnerability\s+audit|distributed\s+(?:system|consensus|locking|cache)|state\s+machine\s+design|schema\s+migration|end[- ]to[- ]end\s+(?:pipeline|architecture|spec)|cross[- ]layer|memory\s+leak|race\s+condition|deadlock|concurrency\s+model|key\s+rotation|rls\s+polic|bottleneck|trade[- ]?offs?|acceptance\s+criteria|non[- ]goals|deep\s+contextual\s+engineering|domain[- ]specific)"
        + IcuWordBoundaryEnd,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DeepEngineeringRegex();

    [GeneratedRegex(
        IcuWordBoundaryStart
        + @"(?:design|architect|audit|refactor|migrate|spec\s+out|specification|requirements?|constraints?|verification|latency\s+budget|sla|failure\s+modes?|edge\s+cases?|pipeline|protocol|authentication|authorization|rbac)"
        + IcuWordBoundaryEnd,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpecEngineeringRegex();
}
