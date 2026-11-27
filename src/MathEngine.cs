using System;
using System.Collections.Generic;
using System.Globalization;

namespace GrafeqMath
{
    public enum ComparisonKind { Equal, Less, LessOrEqual, Greater, GreaterOrEqual }

    /// <summary>A comparison represented by its signed left-minus-right residual.</summary>
    public sealed class Constraint
    {
        public Func<double, double, double> Evaluate;
        public ComparisonKind Kind;
        public bool IsEquality;

        public bool Accept(double x, double y, double tolerance)
        {
            double value = Evaluate(x, y);
            if (double.IsNaN(value) || double.IsInfinity(value)) return false;
            switch (Kind)
            {
                case ComparisonKind.Equal:
                    return Math.Abs(value) <= Math.Max(0, tolerance);
                case ComparisonKind.Less: return value < 0;
                case ComparisonKind.LessOrEqual: return value <= 0;
                case ComparisonKind.Greater: return value > 0;
                case ComparisonKind.GreaterOrEqual: return value >= 0;
                default: return false;
            }
        }
    }

    public sealed class CompiledRelation
    {
        public List<Constraint> Constraints = new List<Constraint>();
        public bool HasEquality;

        public bool Contains(double x, double y, double equalityTolerance)
        {
            if (!MathEngine.IsFinite(x) || !MathEngine.IsFinite(y)) return false;
            for (int i = 0; i < Constraints.Count; i++)
                if (!Constraints[i].Accept(x, y, equalityTolerance)) return false;
            return Constraints.Count > 0;
        }
    }

    /// <summary>
    /// A bounded recursive-descent parser. It interprets mathematical nodes only;
    /// it never executes source text, invokes reflection, or accesses files/network.
    /// Functions use real-valued doubles; trigonometric arguments are in radians.
    /// </summary>
    public static class MathEngine
    {
        private const int MaxConditionLength = 2048;
        private const int MaxTotalLength = 16384;
        private const int MaxConditions = 64;
        private const int MaxComparisons = 128;

        public static CompiledRelation Compile(IEnumerable<string> conditions)
        {
            if (conditions == null) throw new FormatException("Adicione pelo menos uma condição.");
            CompiledRelation result = new CompiledRelation();
            int count = 0;
            int length = 0;
            foreach (string raw in conditions)
            {
                count++;
                if (count > MaxConditions) throw new FormatException("Use no máximo 64 condições por peça.");
                if (string.IsNullOrWhiteSpace(raw))
                    throw new FormatException("A condição " + count + " está vazia. Digite uma equação ou desigualdade.");
                length += raw.Length;
                if (raw.Length > MaxConditionLength || length > MaxTotalLength)
                    throw new FormatException("A fórmula é muito longa. Divida o desenho em peças menores.");
                try
                {
                    CompileCondition(raw, result);
                }
                catch (FormatException ex)
                {
                    throw new FormatException("Condição " + count + ": " + ex.Message, ex);
                }
                if (result.Constraints.Count > MaxComparisons)
                    throw new FormatException("Use no máximo 128 comparações por peça.");
            }
            if (count == 0) throw new FormatException("Adicione pelo menos uma condição.");
            return result;
        }

        internal static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static void CompileCondition(string raw, CompiledRelation result)
        {
            List<string> expressions = new List<string>();
            List<ComparisonKind> kinds = new List<ComparisonKind>();
            int start = 0;
            int depth = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '(') depth++;
                else if (ch == ')') depth--;
                if (depth < 0) throw new FormatException("Há um parêntese de fechamento sem abertura.");
                if (depth > 64) throw new FormatException("Há muitos níveis de parênteses. Simplifique a fórmula.");
                if (depth != 0 || (ch != '=' && ch != '<' && ch != '>' && ch != '≤' && ch != '≥')) continue;
                expressions.Add(raw.Substring(start, i - start));
                ComparisonKind kind;
                if (ch == '=') kind = ComparisonKind.Equal;
                else if (ch == '≤') kind = ComparisonKind.LessOrEqual;
                else if (ch == '≥') kind = ComparisonKind.GreaterOrEqual;
                else if (ch == '<') kind = ComparisonKind.Less;
                else kind = ComparisonKind.Greater;
                if ((ch == '<' || ch == '>') && i + 1 < raw.Length && raw[i + 1] == '=')
                {
                    kind = ch == '<' ? ComparisonKind.LessOrEqual : ComparisonKind.GreaterOrEqual;
                    i++;
                }
                kinds.Add(kind);
                if (kinds.Count > MaxComparisons) throw new FormatException("Há comparações demais nesta condição.");
                start = i + 1;
            }
            if (depth != 0) throw new FormatException("Feche todos os parênteses da fórmula.");
            if (kinds.Count == 0)
                throw new FormatException("Use uma comparação, como y=x^2 ou x^2+y^2<=9.");
            expressions.Add(raw.Substring(start));
            List<Node> nodes = new List<Node>();
            for (int i = 0; i < expressions.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(expressions[i]))
                    throw new FormatException("Falta uma expressão antes ou depois do sinal de comparação.");
                nodes.Add(new Parser(expressions[i]).Parse());
            }
            for (int i = 0; i < kinds.Count; i++)
            {
                Node left = nodes[i];
                Node right = nodes[i + 1];
                Constraint constraint = new Constraint();
                constraint.Kind = kinds[i];
                constraint.IsEquality = kinds[i] == ComparisonKind.Equal;
                constraint.Evaluate = delegate(double x, double y)
                {
                    double a = left.Value(x, y);
                    double b = right.Value(x, y);
                    if (!IsFinite(a) || !IsFinite(b)) return double.NaN;
                    return a - b;
                };
                result.Constraints.Add(constraint);
                result.HasEquality = result.HasEquality || constraint.IsEquality;
            }
        }

        private abstract class Node
        {
            public abstract double Value(double x, double y);
        }

        private sealed class ConstantNode : Node
        {
            private readonly double value;
            public ConstantNode(double value) { this.value = value; }
            public override double Value(double x, double y) { return value; }
        }

        private sealed class VariableNode : Node
        {
            private readonly bool isX;
            public VariableNode(bool isX) { this.isX = isX; }
            public override double Value(double x, double y) { return isX ? x : y; }
        }

        private sealed class UnaryNode : Node
        {
            private readonly Node node;
            public UnaryNode(Node node) { this.node = node; }
            public override double Value(double x, double y) { return -node.Value(x, y); }
        }

        private sealed class BinaryNode : Node
        {
            private readonly char op;
            private readonly Node left;
            private readonly Node right;
            public BinaryNode(char op, Node left, Node right) { this.op = op; this.left = left; this.right = right; }
            public override double Value(double x, double y)
            {
                double a = left.Value(x, y);
                double b = right.Value(x, y);
                // An undefined subexpression must stay undefined, even in 0*(1/0) or (1/0)^0.
                if (!IsFinite(a) || !IsFinite(b)) return double.NaN;
                switch (op)
                {
                    case '+': return a + b;
                    case '-': return a - b;
                    case '*': return a * b;
                    case '/': return b == 0 ? double.NaN : a / b;
                    case '^': return Math.Pow(a, b);
                    default: return double.NaN;
                }
            }
        }

        private sealed class FunctionNode : Node
        {
            private readonly string name;
            private readonly Node first;
            private readonly Node second;
            public FunctionNode(string name, Node first, Node second) { this.name = name; this.first = first; this.second = second; }
            public override double Value(double x, double y)
            {
                double a = first.Value(x, y);
                if (!IsFinite(a)) return double.NaN;
                switch (name)
                {
                    case "abs": return Math.Abs(a);
                    case "sqrt": return Math.Sqrt(a);
                    case "sin": return Math.Sin(a);
                    case "cos": return Math.Cos(a);
                    case "tan": return Math.Tan(a);
                    case "exp": return Math.Exp(a);
                    case "ln": return Math.Log(a);
                    case "log": return Math.Log10(a);
                    case "min":
                    case "max":
                        double b = second.Value(x, y);
                        if (!IsFinite(b)) return double.NaN;
                        return name == "min" ? Math.Min(a, b) : Math.Max(a, b);
                    default: return double.NaN;
                }
            }
        }

        private enum TokenKind { End, Number, Name, Plus, Minus, Star, Slash, Power, Open, Close, Pipe, Comma }

        private sealed class Parser
        {
            private readonly string text;
            private int position;
            private int tokenStart;
            private int tokens;
            private int nesting;
            private TokenKind current;
            private double number;
            private string name;

            public Parser(string text) { this.text = text; Next(); }

            public Node Parse()
            {
                Node node = Additive();
                if (current != TokenKind.End)
                {
                    if (current == TokenKind.Number || current == TokenKind.Name || current == TokenKind.Open)
                        throw Error("Falta um operador. Use *, por exemplo 2*x, para multiplicar.");
                    if (current == TokenKind.Comma)
                        throw Error("Use ponto no número decimal. A vírgula separa argumentos de min e max.");
                    throw Error("Há um símbolo ou fechamento inesperado na expressão.");
                }
                return node;
            }

            private Node Additive()
            {
                Enter();
                try
                {
                    Node node = Multiplicative();
                    while (current == TokenKind.Plus || current == TokenKind.Minus)
                    {
                        char op = current == TokenKind.Plus ? '+' : '-';
                        Next(); node = new BinaryNode(op, node, Multiplicative());
                    }
                    return node;
                }
                finally { nesting--; }
            }

            private Node Multiplicative()
            {
                Node node = Unary();
                while (current == TokenKind.Star || current == TokenKind.Slash)
                {
                    char op = current == TokenKind.Star ? '*' : '/';
                    Next(); node = new BinaryNode(op, node, Unary());
                }
                return node;
            }

            private Node Unary()
            {
                Enter();
                try
                {
                    if (current == TokenKind.Plus) { Next(); return Unary(); }
                    if (current == TokenKind.Minus) { Next(); return new UnaryNode(Unary()); }
                    return Power();
                }
                finally { nesting--; }
            }

            private Node Power()
            {
                Node node = Primary();
                if (current == TokenKind.Power)
                {
                    Next(); node = new BinaryNode('^', node, Unary());
                }
                return node;
            }

            private Node Primary()
            {
                if (current == TokenKind.Number)
                {
                    Node node = new ConstantNode(number); Next(); return node;
                }
                if (current == TokenKind.Name)
                {
                    string function = name; Next();
                    if (function == "x" || function == "y") return new VariableNode(function == "x");
                    if (function == "pi") return new ConstantNode(Math.PI);
                    if (function == "e") return new ConstantNode(Math.E);
                    if (!IsFunction(function))
                        throw Error("Nome desconhecido: " + function + ". Use x, y ou uma função disponível em minúsculas.");
                    Require(TokenKind.Open, "Use parênteses no argumento, como " + function + "(x).");
                    Next(); Node first = Additive(); Node second = null;
                    if (function == "min" || function == "max")
                    {
                        Require(TokenKind.Comma, function + " precisa de dois argumentos separados por vírgula.");
                        Next(); second = Additive();
                    }
                    Require(TokenKind.Close, "Feche os parênteses da função e confira o número de argumentos.");
                    Next(); return new FunctionNode(function, first, second);
                }
                if (current == TokenKind.Open)
                {
                    Next(); Node node = Additive();
                    Require(TokenKind.Close, "Falta fechar um parêntese.");
                    Next(); return node;
                }
                if (current == TokenKind.Pipe)
                {
                    Next(); Node node = Additive();
                    Require(TokenKind.Pipe, "Feche o valor absoluto com |, como |x|.");
                    Next(); return new FunctionNode("abs", node, null);
                }
                throw Error("Falta um número, uma variável ou uma expressão.");
            }

            private static bool IsFunction(string value)
            {
                return value == "sqrt" || value == "sin" || value == "cos" || value == "tan" ||
                    value == "abs" || value == "exp" || value == "ln" || value == "log" ||
                    value == "min" || value == "max";
            }

            private void Enter()
            {
                nesting++;
                if (nesting > 96) throw Error("A expressão tem níveis demais. Simplifique parênteses e potências.");
            }

            private void Require(TokenKind kind, string message)
            {
                if (current != kind) throw Error(message);
            }

            private FormatException Error(string message)
            {
                return new FormatException(message + " Posição " + (tokenStart + 1) + ".");
            }

            private void Next()
            {
                if (++tokens > 768) throw Error("A expressão tem símbolos demais. Divida-a em peças menores.");
                while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
                tokenStart = position;
                if (position >= text.Length) { current = TokenKind.End; return; }
                char ch = text[position++];
                switch (ch)
                {
                    case '+': current = TokenKind.Plus; return;
                    case '-': current = TokenKind.Minus; return;
                    case '*': current = TokenKind.Star; return;
                    case '/': current = TokenKind.Slash; return;
                    case '^': current = TokenKind.Power; return;
                    case '(': current = TokenKind.Open; return;
                    case ')': current = TokenKind.Close; return;
                    case '|': current = TokenKind.Pipe; return;
                    case ',': current = TokenKind.Comma; return;
                }
                if (char.IsDigit(ch) || ch == '.')
                {
                    bool exponent = false;
                    while (position < text.Length)
                    {
                        char n = text[position];
                        if (char.IsDigit(n) || n == '.') { position++; continue; }
                        if (!exponent && (n == 'e' || n == 'E'))
                        {
                            exponent = true; position++;
                            if (position < text.Length && (text[position] == '+' || text[position] == '-')) position++;
                            continue;
                        }
                        break;
                    }
                    string literal = text.Substring(tokenStart, position - tokenStart);
                    if (!double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || !IsFinite(number))
                        throw Error("Número inválido: " + literal + ". Use ponto decimal e valores finitos.");
                    current = TokenKind.Number; return;
                }
                if (char.IsLetter(ch))
                {
                    while (position < text.Length && char.IsLetter(text[position])) position++;
                    name = text.Substring(tokenStart, position - tokenStart);
                    current = TokenKind.Name; return;
                }
                throw Error("Símbolo não reconhecido: " + ch + ".");
            }
        }
    }
}
