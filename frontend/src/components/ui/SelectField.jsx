import './FormField.css';
import './SelectField.css';

export default function SelectField({ label, name, value, onChange, options, required = false }) {
  return (
    <label className="field">
      <span className="field-label">{label}{required && <span aria-hidden="true"> *</span>}</span>
      <span className="select-shell">
        <select name={name} value={value ?? ''} onChange={event => onChange(name, event.target.value)} required={required}>
          {options.map(option => {
            const optionValue = typeof option === 'string' ? option : option.value;
            const optionLabel = typeof option === 'string' ? option : option.label;
            return <option key={optionValue} value={optionValue}>{optionLabel}</option>;
          })}
        </select>
      </span>
    </label>
  );
}
