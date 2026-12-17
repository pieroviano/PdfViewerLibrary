// Ported from pdf.js src/core/postscript/ast.js (the program AST classes and the recursive-descent Parser;
// pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// Not ported: the stack-to-tree optimizer (PSStackToTree) and the tree AST nodes, which only feed the
// JS-source and wasm compilers that are left out.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Functions
{
    internal enum PsNodeType
    {
        Program = 0,
        Block = 1,
        Number = 2,
        Operator = 3,
        If = 4,
        IfElse = 5
    }

    internal abstract class PsNode
    {
        protected PsNode(PsNodeType type) { Type = type; }
        public PsNodeType Type { get; private set; }
    }

    /// <summary>The root node; wraps the outermost <c>{ ... }</c> of a Type 4 function body.</summary>
    internal sealed class PsProgram : PsNode
    {
        public PsProgram(PsBlock body) : base(PsNodeType.Program) { Body = body; }
        public PsBlock Body { get; private set; }
    }

    internal sealed class PsBlock : PsNode
    {
        public PsBlock(List<PsNode> instructions) : base(PsNodeType.Block) { Instructions = instructions; }
        public List<PsNode> Instructions { get; private set; }
    }

    internal sealed class PsNumber : PsNode
    {
        public PsNumber(double value) : base(PsNodeType.Number) { Value = value; }
        public double Value { get; private set; }
    }

    /// <summary>A regular operator (not <c>if</c> / <c>ifelse</c>); <see cref="Op"/> is a <see cref="PsToken"/> id.</summary>
    internal sealed class PsOperator : PsNode
    {
        public PsOperator(int op) : base(PsNodeType.Operator) { Op = op; }
        public int Op { get; private set; }
    }

    internal sealed class PsIf : PsNode
    {
        public PsIf(PsBlock then) : base(PsNodeType.If) { Then = then; }
        public PsBlock Then { get; private set; }
    }

    internal sealed class PsIfElse : PsNode
    {
        public PsIfElse(PsBlock then, PsBlock otherwise) : base(PsNodeType.IfElse)
        {
            Then = then;
            Otherwise = otherwise;
        }

        public PsBlock Then { get; private set; }
        public PsBlock Otherwise { get; private set; }
    }

    /// <summary>Recursive-descent parser of Type 4 function bodies (pdf.js <c>ast.js</c> <c>Parser</c>).</summary>
    internal sealed class PostScriptParser
    {
        // Limit procedure nesting in the recursive parser and interpreter.
        private const int MaxNestingDepth = 1000;

        private readonly PostScriptLexer _lexer;
        private PsTokenInfo _token;
        private int _depth;

        public PostScriptParser(PostScriptLexer lexer) { _lexer = lexer; }

        /// <summary>Tokenizes and parses a function body given as a decoded string (pdf.js <c>parsePostScriptFunction</c>).</summary>
        public static PsProgram ParseFunction(string source)
        {
            return new PostScriptParser(new PostScriptLexer(source)).Parse();
        }

        private static bool IsRegularOperator(int id)
        {
            return id >= PsToken.True && id < PsToken.If;
        }

        private void Advance() { _token = _lexer.Next(); }

        private PsTokenInfo Expect(int id)
        {
            if (_token.Id != id)
            {
                throw new FormatError("PostScript function: expected token id " + id + ", got " + _token.Id + ".");
            }
            PsTokenInfo tok = _token;
            Advance();
            return tok;
        }

        /// <summary>
        /// program ::= '{' block '}'; block ::= instruction*;
        /// instruction ::= number | operator | '{' block '}' 'if' | '{' block '}' '{' block '}' 'ifelse'.
        /// </summary>
        public PsProgram Parse()
        {
            Advance();
            Expect(PsToken.LBrace);
            PsBlock block = ParseBlock();
            Expect(PsToken.RBrace);
            if (_token.Id != PsToken.Eof)
            {
                PdfLog.Warn("PostScript function: unexpected content after closing brace.");
            }
            return new PsProgram(block);
        }

        private PsBlock ParseBlock()
        {
            var instructions = new List<PsNode>();
            while (true)
            {
                PsTokenInfo tok = _token;
                switch (tok.Id)
                {
                    case PsToken.Number:
                        instructions.Add(new PsNumber(tok.Number));
                        Advance();
                        break;

                    case PsToken.LBrace:
                    {
                        // Start of a sub-procedure: must be followed by 'if' or '{ } ifelse'.
                        if (++_depth > MaxNestingDepth)
                        {
                            throw new FormatError("PostScript function: procedures are nested too deeply.");
                        }
                        Advance();
                        PsBlock thenBlock = ParseBlock();
                        Expect(PsToken.RBrace);

                        if (_token.Id == PsToken.If)
                        {
                            Advance();
                            instructions.Add(new PsIf(thenBlock));
                        }
                        else if (_token.Id == PsToken.LBrace)
                        {
                            Advance();
                            PsBlock elseBlock = ParseBlock();
                            Expect(PsToken.RBrace);
                            Expect(PsToken.IfElse);
                            instructions.Add(new PsIfElse(thenBlock, elseBlock));
                        }
                        else
                        {
                            throw new FormatError(
                                "PostScript function: a procedure block must be followed by 'if' or '{\u2026} ifelse'.");
                        }
                        _depth--;
                        break;
                    }

                    case PsToken.RBrace:
                    case PsToken.Eof:
                        // End of this block; the caller consumes the '}'.
                        return new PsBlock(instructions);

                    case PsToken.If:
                    case PsToken.IfElse:
                        throw new FormatError("PostScript function: unexpected '" + tok.Name + "' operator.");

                    default:
                        if (IsRegularOperator(tok.Id))
                        {
                            instructions.Add(new PsOperator(tok.Id));
                            Advance();
                            break;
                        }
                        throw new FormatError("PostScript function: unexpected token id " + tok.Id + ".");
                }
            }
        }
    }
}
