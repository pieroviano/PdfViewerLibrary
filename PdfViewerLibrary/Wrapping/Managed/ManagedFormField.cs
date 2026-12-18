using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>A terminal field of a <see cref="ManagedForm" />; all work goes through the form, which holds the locks.</summary>
    internal sealed class ManagedFormField : IPdfFormField
    {
        private readonly ManagedForm _owner;
        private readonly PdfFormFieldKind _kind;
        private readonly PdfFormFieldFlags _flags;
        private readonly string _partialName;
        private List<ManagedFormWidget> _widgets;

        // Called under the form's locks, with the engine field of the current generation.
        public ManagedFormField(ManagedForm owner, int index, AcroFormField engine, int generation, int epoch)
        {
            _owner = owner;
            Index = index;
            Engine = engine;
            Generation = generation;
            Epoch = epoch;
            FullNameCache = engine.FullName;
            _kind = KindOf(engine.Kind);
            _flags = (PdfFormFieldFlags) (engine.Flags & ~((1 << 15) | (1 << 16) | (1 << 17)));
            var partial = engine.Dict.Get("T") as string;
            _partialName = partial == null ? string.Empty : PdfViewerLibrary.Engine.Document.PdfStringUtils.StringToPdfString(partial);
        }

        public int Index { get; }

        public AcroFormField Engine { get; private set; }

        public int Generation { get; private set; }

        public int Epoch { get; }

        public string FullNameCache { get; }

        public string FullName => FullNameCache;

        public string PartialName => _partialName;

        public string AlternateName =>
            _owner.ReadField(this, (form, engine) => engine.PrimaryAnnotation?.AlternativeText ?? string.Empty);

        public PdfFormFieldKind Kind => _kind;

        public PdfFormFieldFlags Flags => _flags;

        public bool IsReadOnly => _owner.ReadField(this, (form, engine) => ManagedForm.IsReadOnly(form, engine));

        public string Value
        {
            get
            {
                return _owner.ReadField(this, (form, engine) =>
                {
                    var value = form.GetValue(engine);
                    var many = value as string[];
                    return many != null ? (many.Length > 0 ? many[0] : string.Empty) : value as string;
                });
            }
            set
            {
                _owner.SetField(this, (form, engine) => form.SetValue(engine, value));
            }
        }

        public IList<string> Values
        {
            get
            {
                return _owner.ReadField(this, (form, engine) => (IList<string>) ManagedForm.ValuesOf(form, engine));
            }
            set
            {
                if (value == null)
                {
                    throw new ArgumentNullException(nameof(value));
                }

                var list = value.ToList();
                _owner.SetField(this, (form, engine) =>
                {
                    if (engine.Kind == AcroFormFieldKind.ListBox && (engine.Flags & (int) PdfFormFieldFlags.MultiSelect) != 0)
                    {
                        form.SetValue(engine, list.ToArray());
                    }
                    else if (list.Count > 1)
                    {
                        throw new ArgumentException("Only a multiple selection list box takes several values.", nameof(value));
                    }
                    else
                    {
                        form.SetValue(engine, list.Count == 0 ? string.Empty : list[0]);
                    }
                });
            }
        }

        public bool Checked
        {
            get
            {
                if (_kind != PdfFormFieldKind.CheckBox && _kind != PdfFormFieldKind.RadioGroup)
                {
                    return false;
                }

                var values = Values;
                return values.Count > 0 && values[0] != "Off";
            }
            set
            {
                if (_kind != PdfFormFieldKind.CheckBox && _kind != PdfFormFieldKind.RadioGroup)
                {
                    throw new ArgumentException("Only check boxes and radio groups can be checked.", nameof(value));
                }

                _owner.SetField(this, (form, engine) => form.SetValue(engine, value));
            }
        }

        public string DefaultValue
        {
            get
            {
                return _owner.ReadField(this, (form, engine) =>
                {
                    var value = engine.DefaultValue;
                    var list = value as IEnumerable<string>;
                    return value is string ? (string) value : list != null ? list.FirstOrDefault() ?? string.Empty : string.Empty;
                });
            }
        }

        public int MaxLength
        {
            get
            {
                return _owner.ReadField(this, (form, engine) => (engine.PrimaryAnnotation as TextWidgetAnnotation)?.MaxLen ?? 0);
            }
        }

        public IList<PdfFormOption> Options
        {
            get
            {
                return _owner.ReadField(this, (form, engine) =>
                {
                    var choice = engine.PrimaryAnnotation as ChoiceWidgetAnnotation;
                    var options = new List<PdfFormOption>();
                    if (choice != null)
                    {
                        options.AddRange(choice.Options.Select(o => new PdfFormOption(o.ExportValue, o.DisplayValue)));
                    }

                    return (IList<PdfFormOption>) options;
                });
            }
        }

        public IList<IPdfFormWidget> Widgets
        {
            get
            {
                return _owner.ReadField(this, (form, engine) => (IList<IPdfFormWidget>) WidgetWrappers().Cast<IPdfFormWidget>().ToList());
            }
        }

        public bool IsSigned
        {
            get
            {
                return _owner.ReadField(this, (form, engine) => (engine.PrimaryAnnotation as SignatureWidgetAnnotation)?.HasValue ?? false);
            }
        }

        // Called under the form's locks.
        internal IList<FieldWidget> EngineWidgetsUnderLock()
        {
            return Engine.Widgets;
        }

        internal IPdfFormWidget WidgetWrapper(int index)
        {
            return WidgetWrappers()[index];
        }

        internal void Rebind(AcroFormField engine, int generation)
        {
            Engine = engine;
            Generation = generation;
        }

        // The wrappers are built once, for the widget count of the first generation; a reload rarely changes it.
        private List<ManagedFormWidget> WidgetWrappers()
        {
            if (_widgets == null || _widgets.Count != Engine.Widgets.Count)
            {
                _widgets = new List<ManagedFormWidget>();
                for (var i = 0; i < Engine.Widgets.Count; i++)
                {
                    _widgets.Add(new ManagedFormWidget(_owner, this, i));
                }
            }

            return _widgets;
        }

        private static PdfFormFieldKind KindOf(AcroFormFieldKind kind)
        {
            switch (kind)
            {
                case AcroFormFieldKind.CheckBox: return PdfFormFieldKind.CheckBox;
                case AcroFormFieldKind.RadioButton: return PdfFormFieldKind.RadioGroup;
                case AcroFormFieldKind.PushButton: return PdfFormFieldKind.PushButton;
                case AcroFormFieldKind.ComboBox: return PdfFormFieldKind.ComboBox;
                case AcroFormFieldKind.ListBox: return PdfFormFieldKind.ListBox;
                case AcroFormFieldKind.Signature: return PdfFormFieldKind.Signature;
                default: return PdfFormFieldKind.Text;
            }
        }
    }

    /// <summary>A widget of a <see cref="ManagedFormField" />, by index into the widgets of the field.</summary>
    internal sealed class ManagedFormWidget : IPdfFormWidget
    {
        public ManagedFormWidget(ManagedForm owner, ManagedFormField fieldWrapper, int index)
        {
            Owner = owner;
            FieldWrapper = fieldWrapper;
            Index = index;
        }

        public ManagedForm Owner { get; }

        public ManagedFormField FieldWrapper { get; }

        public int Index { get; }

        public IPdfFormField Field => FieldWrapper;

        public int Page => Owner.ReadWidget(this, (form, widget) => widget.PageIndex < 0 ? 0 : widget.PageIndex + 1);

        public RectangleF Rectangle
        {
            get
            {
                return Owner.ReadWidget(this, (form, widget) =>
                {
                    var annotation = widget.Annotation;
                    if (annotation == null)
                    {
                        return RectangleF.Empty;
                    }

                    var rect = annotation.Rect;
                    return new RectangleF((float) rect[0], (float) rect[1], (float) (rect[2] - rect[0]), (float) (rect[3] - rect[1]));
                });
            }
        }

        public string ExportValue
        {
            get
            {
                return Owner.ReadWidget(this, (form, widget) =>
                {
                    var button = widget.Annotation as ButtonWidgetAnnotation;
                    if (button == null || button.PushButton)
                    {
                        return null;
                    }

                    return button.CheckBox ? button.ExportValue : button.ButtonValue;
                });
            }
        }

        public bool IsHidden
        {
            get
            {
                return Owner.ReadWidget(this, (form, widget) =>
                {
                    var annotation = widget.Annotation;
                    return annotation != null && (annotation.Flags & (AnnotationFlag.Hidden | AnnotationFlag.NoView)) != 0;
                });
            }
        }
    }
}
