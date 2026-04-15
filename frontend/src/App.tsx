import { useState, useEffect, useCallback, useRef } from 'react';
import './App.css';
import type { DBMVMTConfig, ResponseCurve, Theme } from './types';
import { OG_PRESET, PARAMETER_DEFINITIONS } from './types';
import {
  Save,
  RotateCcw,
  ChevronDown,
  Moon,
  Sun,
  Activity,
  Settings,
  Sliders,
  Info,
  X,
  Minus,
  Square,
  Cpu,
  BarChart3,
  Keyboard
} from 'lucide-react';

type AppView = 'tuning' | 'settings' | 'about';
type WindowAction = 'minimize' | 'maximize' | 'close';

type HostStatePayload = {
  config: DBMVMTConfig;
  responseCurve: ResponseCurve;
  theme: Theme;
  debugMode: boolean;
  globalHotkeysEnabled: boolean;
  autoSaveEnabled: boolean;
  minimizeToTrayEnabled: boolean;
  toggleHotkey: string;
  hasChanges: boolean;
  statusMessage: string;
};

type HostMessage =
  | { type: 'state'; payload: HostStatePayload }
  | { type: 'save-result'; success: boolean; message: string };

declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: unknown) => void;
        addEventListener: (event: 'message', listener: (event: { data: unknown }) => void) => void;
        removeEventListener: (event: 'message', listener: (event: { data: unknown }) => void) => void;
      };
    };
  }
}

function hasHostBridge(): boolean {
  return !!window.chrome?.webview;
}

function postHostMessage(message: unknown): void {
  if (!hasHostBridge()) {
    return;
  }

  window.chrome!.webview!.postMessage(message);
}

// Parameter Slider Component
interface ParameterSliderProps {
  label: string;
  description?: string;
  recommended?: string;
  value: number;
  min: number;
  max: number;
  step: number;
  unit?: string;
  onChange: (value: number) => void;
}

function ParameterSlider({
  label,
  description,
  recommended,
  value,
  min,
  max,
  step,
  unit,
  onChange
}: ParameterSliderProps) {
  const percentage = ((value - min) / (max - min)) * 100;

  return (
    <div className="parameter-row group">
      <div className="parameter-label-block">
        <div className="parameter-label">{label}</div>
        {(description || recommended) && (
          <div className="parameter-meta">
            {description && <div className="parameter-desc">{description}</div>}
            {recommended && <div className="parameter-recommended">Recommended: {recommended}</div>}
          </div>
        )}
      </div>
      <div className="parameter-slider-container">
        <input
          type="range"
          min={min}
          max={max}
          step={step}
          value={value}
          onChange={(e) => onChange(parseFloat(e.target.value))}
          className="parameter-slider"
          style={{
            background: `linear-gradient(to right, var(--cyan) 0%, var(--cyan) ${percentage}%, hsl(var(--muted)) ${percentage}%, hsl(var(--muted)) 100%)`
          }}
        />
      </div>
      <div className="parameter-input-wrapper">
        <input
          type="number"
          value={value.toFixed(step < 0.01 ? 3 : step < 1 ? 2 : 0)}
          onChange={(e) => {
            const val = parseFloat(e.target.value);
            if (!isNaN(val)) {
              onChange(Math.max(min, Math.min(max, val)));
            }
          }}
          className="parameter-input"
          step={step}
        />
        {unit && <span className="parameter-unit">{unit}</span>}
      </div>
    </div>
  );
}

// Select Dropdown Component
interface SelectProps {
  value: string;
  onChange: (value: string) => void;
  options: { value: string; label: string }[];
  label: string;
  icon?: React.ReactNode;
}

function Select({ value, onChange, options, label, icon }: SelectProps) {
  const [isOpen, setIsOpen] = useState(false);
  const selectRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (selectRef.current && !selectRef.current.contains(event.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, []);

  const selectedOption = options.find(opt => opt.value === value);

  return (
    <div ref={selectRef} className="select-wrapper">
      <span className="select-label">{label}</span>
      <button
        onClick={() => setIsOpen(!isOpen)}
        className="select-button"
      >
        {icon}
        <span className="select-value">{selectedOption?.label}</span>
        <ChevronDown className={`select-chevron ${isOpen ? 'open' : ''}`} />
      </button>
      {isOpen && (
        <div className="select-dropdown">
          {options.map((option) => (
            <button
              key={option.value}
              onClick={() => {
                onChange(option.value);
                setIsOpen(false);
              }}
              className={`select-option ${option.value === value ? 'selected' : ''}`}
            >
              {option.label}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

// Window Title Bar Component
function TitleBar({
  onWindowAction,
  showWindowButtons,
}: {
  onWindowAction: (action: WindowAction) => void;
  showWindowButtons: boolean;
}) {
  return (
    <div className="title-bar">
      <div className="title-bar-left">
        <Activity className="title-bar-icon" />
        <span className="title-bar-text">DBMVMT</span>
        <span className="title-bar-version">v2.4.0</span>
      </div>
      <div className="title-bar-drag" />
      {showWindowButtons && (
        <div className="title-bar-buttons">
          <button className="title-bar-btn minimize" onClick={() => onWindowAction('minimize')}>
            <Minus className="w-3 h-3" />
          </button>
          <button className="title-bar-btn maximize" onClick={() => onWindowAction('maximize')}>
            <Square className="w-3 h-3" />
          </button>
          <button className="title-bar-btn close" onClick={() => onWindowAction('close')}>
            <X className="w-3 h-3" />
          </button>
        </div>
      )}
    </div>
  );
}

// Sidebar Component
function Sidebar({
  currentView,
  setView,
  hasChanges
}: {
  currentView: AppView;
  setView: (view: AppView) => void;
  hasChanges: boolean;
}) {
  return (
    <div className="sidebar">
      <div className="sidebar-header">
        <div className="sidebar-logo">
          <Activity className="w-6 h-6 text-cyan" />
        </div>
      </div>

      <nav className="sidebar-nav">
        <button
          onClick={() => setView('tuning')}
          className={`sidebar-nav-item ${currentView === 'tuning' ? 'active' : ''}`}
        >
          <Sliders className="w-5 h-5" />
          <span>Tuning</span>
          {hasChanges && <span className="sidebar-badge" />}
        </button>
        <button
          onClick={() => setView('settings')}
          className={`sidebar-nav-item ${currentView === 'settings' ? 'active' : ''}`}
        >
          <Settings className="w-5 h-5" />
          <span>Settings</span>
        </button>
        <button
          onClick={() => setView('about')}
          className={`sidebar-nav-item ${currentView === 'about' ? 'active' : ''}`}
        >
          <Info className="w-5 h-5" />
          <span>About</span>
        </button>
      </nav>

      <div className="sidebar-footer">
        <div className="sidebar-status">
          <Cpu className="w-4 h-4" />
          <span>Active</span>
        </div>
      </div>
    </div>
  );
}

// Tuning View Component
function TuningView({
  config,
  updateParameter,
  responseCurve,
  setResponseCurve,
  theme,
  setTheme,
  hasChanges,
  statusMessage,
  isSaving,
  handleSave,
  handleResetOG,
}: {
  config: DBMVMTConfig;
  updateParameter: (key: keyof DBMVMTConfig, value: number) => void;
  responseCurve: ResponseCurve;
  setResponseCurve: (v: ResponseCurve) => void;
  theme: Theme;
  setTheme: (v: Theme) => void;
  hasChanges: boolean;
  statusMessage: string;
  isSaving: boolean;
  handleSave: () => void;
  handleResetOG: () => void;
}) {
  const responseCurveOptions = [
    { value: 'power', label: 'Power' },
    { value: 'expo', label: 'Expo' },
    { value: 'linear', label: 'Linear' },
  ];

  const themeOptions = [
    { value: 'dark', label: 'Dark' },
    { value: 'light', label: 'Light' },
  ];

  return (
    <div className="tuning-view">
      <div className="tuning-header">
        <div className="tuning-header-left">
          <BarChart3 className="w-5 h-5 text-cyan" />
          <h2>Live Tuning</h2>
          <span className="tuning-subtitle">Changes apply instantly. Save writes config.</span>
        </div>
        <div className={`tuning-status ${hasChanges ? 'pending' : 'saved'}`}>
          {statusMessage}
        </div>
      </div>

      <div className="tuning-content">
        <div className="parameters-panel">
          <div className="parameters-list">
            {PARAMETER_DEFINITIONS.map((param) => (
              <ParameterSlider
                key={param.key}
                label={param.label}
                description={param.description}
                recommended={param.recommended}
                value={config[param.key as keyof DBMVMTConfig]}
                min={param.min}
                max={param.max}
                step={param.step}
                unit={param.unit}
                onChange={(value) => updateParameter(param.key as keyof DBMVMTConfig, value)}
              />
            ))}
          </div>
        </div>
      </div>

      <div className="tuning-footer">
        <div className="tuning-actions">
          <button
            onClick={handleSave}
            disabled={isSaving || !hasChanges}
            className="btn btn-primary"
          >
            <Save className={`w-4 h-4 ${isSaving ? 'animate-spin' : ''}`} />
            {isSaving ? 'Saving...' : 'Save'}
          </button>
          <button
            onClick={handleResetOG}
            className="btn btn-secondary"
          >
            <RotateCcw className="w-4 h-4" />
            Reset OG
          </button>
        </div>

        <div className="tuning-options">
          <Select
            label="Response Curve"
            value={responseCurve}
            onChange={(v) => setResponseCurve(v as ResponseCurve)}
            options={responseCurveOptions}
          />
          <Select
            label="Theme"
            value={theme}
            onChange={(v) => setTheme(v as Theme)}
            options={themeOptions}
            icon={theme === 'dark' ? <Moon className="w-4 h-4" /> : <Sun className="w-4 h-4" />}
          />
        </div>
      </div>
    </div>
  );
}

// Settings View Component
function SettingsView({
  autoSaveEnabled,
  onAutoSaveChange,
  minimizeToTrayEnabled,
  onMinimizeToTrayChange,
  globalHotkeysEnabled,
  onGlobalHotkeysChange,
  toggleHotkey,
  debugMode,
  onDebugModeChange,
}: {
  autoSaveEnabled: boolean;
  onAutoSaveChange: (enabled: boolean) => void;
  minimizeToTrayEnabled: boolean;
  onMinimizeToTrayChange: (enabled: boolean) => void;
  globalHotkeysEnabled: boolean;
  onGlobalHotkeysChange: (enabled: boolean) => void;
  toggleHotkey: string;
  debugMode: boolean;
  onDebugModeChange: (enabled: boolean) => void;
}) {
  return (
    <div className="settings-view">
      <div className="settings-header">
        <Settings className="w-5 h-5 text-cyan" />
        <h2>Settings</h2>
      </div>

      <div className="settings-content">
        <div className="settings-section">
          <h3>General</h3>
          <div className="settings-item">
            <div className="settings-item-info">
              <span className="settings-item-label">Auto-save</span>
              <span className="settings-item-desc">Persist instantly as you tune</span>
            </div>
            <label className="toggle">
              <input
                type="checkbox"
                checked={autoSaveEnabled}
                onChange={(e) => onAutoSaveChange(e.target.checked)}
              />
              <span className="toggle-slider" />
            </label>
          </div>
          <div className="settings-item">
            <div className="settings-item-info">
              <span className="settings-item-label">Minimize to tray</span>
              <span className="settings-item-desc">Keep running in background</span>
            </div>
            <label className="toggle">
              <input
                type="checkbox"
                checked={minimizeToTrayEnabled}
                onChange={(e) => onMinimizeToTrayChange(e.target.checked)}
              />
              <span className="toggle-slider" />
            </label>
          </div>
        </div>

        <div className="settings-section">
          <h3>Input</h3>
          <div className="settings-item">
            <div className="settings-item-info">
              <span className="settings-item-label">Global hotkeys</span>
              <span className="settings-item-desc">Enable remap toggle hotkey ({toggleHotkey})</span>
            </div>
            <label className="toggle">
              <input
                type="checkbox"
                checked={globalHotkeysEnabled}
                onChange={(e) => onGlobalHotkeysChange(e.target.checked)}
              />
              <span className="toggle-slider" />
            </label>
          </div>
        </div>

        <div className="settings-section">
          <h3>Advanced</h3>
          <div className="settings-item">
            <div className="settings-item-info">
              <span className="settings-item-label">Debug mode</span>
              <span className="settings-item-desc">Console diagnostics</span>
            </div>
            <label className="toggle">
              <input
                type="checkbox"
                checked={debugMode}
                onChange={(e) => onDebugModeChange(e.target.checked)}
              />
              <span className="toggle-slider" />
            </label>
          </div>
        </div>
      </div>
    </div>
  );
}

// About View Component
function AboutView() {
  return (
    <div className="about-view">
      <div className="about-content">
        <div className="about-logo">
          <Activity className="w-16 h-16 text-cyan" />
        </div>
        <h2>DBMVMT</h2>
        <p className="about-version">Version 2.4.0</p>
        <p className="about-desc">
          Double movement software with real-time tuning.
          Adjust movement feel and save presets from one dashboard.
        </p>

        <div className="about-links">
          <a href="#" className="about-link">
            <Keyboard className="w-4 h-4" />
            Documentation
          </a>
          <a href="#" className="about-link">
            <BarChart3 className="w-4 h-4" />
            Changelog
          </a>
        </div>

        <div className="about-footer">
          <p>Copyright 2026 DBMVMT</p>
        </div>
      </div>
    </div>
  );
}

// Main App Component
function App() {
  const [config, setConfig] = useState<DBMVMTConfig>(OG_PRESET);
  const [originalConfig, setOriginalConfig] = useState<DBMVMTConfig>(OG_PRESET);
  const [responseCurve, setResponseCurve] = useState<ResponseCurve>('power');
  const [originalCurve, setOriginalCurve] = useState<ResponseCurve>('power');
  const [theme, setTheme] = useState<Theme>('dark');
  const [originalTheme, setOriginalTheme] = useState<Theme>('dark');
  const [debugMode, setDebugMode] = useState(false);
  const [globalHotkeysEnabled, setGlobalHotkeysEnabled] = useState(true);
  const [autoSaveEnabled, setAutoSaveEnabled] = useState(false);
  const [minimizeToTrayEnabled, setMinimizeToTrayEnabled] = useState(true);
  const [toggleHotkey, setToggleHotkey] = useState('F8');
  const [hasChanges, setHasChanges] = useState(false);
  const [statusMessage, setStatusMessage] = useState('Connecting to backend...');
  const [isSaving, setIsSaving] = useState(false);
  const [currentView, setCurrentView] = useState<AppView>('tuning');
  const [hostConnected, setHostConnected] = useState(false);

  useEffect(() => {
    document.documentElement.classList.toggle('light', theme === 'light');
  }, [theme]);

  useEffect(() => {
    if (!hasHostBridge()) {
      setStatusMessage('No host bridge detected (preview mode).');
      return;
    }

    const handleHostMessage = (event: { data: unknown }) => {
      const message = event.data as HostMessage;
      if (!message || typeof message !== 'object' || !('type' in message)) {
        return;
      }

      if (message.type === 'state') {
        const payload = message.payload;
        setConfig(payload.config);
        setResponseCurve(payload.responseCurve);
        setTheme(payload.theme);
        setDebugMode(payload.debugMode);
        setGlobalHotkeysEnabled(payload.globalHotkeysEnabled);
        setAutoSaveEnabled(payload.autoSaveEnabled);
        setMinimizeToTrayEnabled(payload.minimizeToTrayEnabled);
        setToggleHotkey(payload.toggleHotkey);
        setHasChanges(payload.hasChanges);
        setStatusMessage(payload.statusMessage);
        setHostConnected(true);
        return;
      }

      if (message.type === 'save-result') {
        setIsSaving(false);
        setStatusMessage(message.message);
      }
    };

    window.chrome!.webview!.addEventListener('message', handleHostMessage);
    postHostMessage({ type: 'ready' });

    return () => {
      window.chrome!.webview!.removeEventListener('message', handleHostMessage);
    };
  }, []);

  useEffect(() => {
    if (hostConnected) {
      return;
    }

    const changed =
      JSON.stringify(config) !== JSON.stringify(originalConfig)
      || responseCurve !== originalCurve
      || theme !== originalTheme;

    setHasChanges(changed);
    if (!changed && statusMessage.includes('pending')) {
      setStatusMessage('No pending changes');
    }
  }, [config, originalConfig, responseCurve, originalCurve, theme, originalTheme, hostConnected, statusMessage]);

  const updateParameter = useCallback((key: keyof DBMVMTConfig, value: number) => {
    setConfig(prev => ({ ...prev, [key]: value }));
    setStatusMessage('Changes pending...');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-parameter', key, value });
    }
  }, []);

  const handleSetResponseCurve = useCallback((value: ResponseCurve) => {
    setResponseCurve(value);
    setStatusMessage('Changes pending...');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-response-curve', value });
    }
  }, []);

  const handleSetTheme = useCallback((value: Theme) => {
    setTheme(value);
    setStatusMessage('Changes pending...');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-theme', value });
    }
  }, []);

  const handleSetDebugMode = useCallback((enabled: boolean) => {
    setDebugMode(enabled);
    setStatusMessage(enabled ? 'Debug mode enabled.' : 'Debug mode disabled.');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-debug-mode', value: enabled });
    }
  }, []);

  const handleSetGlobalHotkeys = useCallback((enabled: boolean) => {
    setGlobalHotkeysEnabled(enabled);
    setStatusMessage(enabled ? 'Global hotkeys enabled.' : 'Global hotkeys disabled.');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-global-hotkeys', value: enabled });
    }
  }, []);

  const handleSetAutoSave = useCallback((enabled: boolean) => {
    setAutoSaveEnabled(enabled);
    setStatusMessage(enabled ? 'Auto-save enabled.' : 'Auto-save disabled.');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-auto-save', value: enabled });
    }
  }, []);

  const handleSetMinimizeToTray = useCallback((enabled: boolean) => {
    setMinimizeToTrayEnabled(enabled);
    setStatusMessage(enabled ? 'Minimize-to-tray enabled.' : 'Minimize-to-tray disabled.');

    if (hasHostBridge()) {
      postHostMessage({ type: 'set-minimize-to-tray', value: enabled });
    }
  }, []);

  const handleSave = useCallback(async () => {
    if (hasHostBridge()) {
      setIsSaving(true);
      setStatusMessage('Saving...');
      postHostMessage({ type: 'save' });
      return;
    }

    setIsSaving(true);
    setStatusMessage('Saving...');

    try {
      await new Promise(resolve => setTimeout(resolve, 400));
      setOriginalConfig(config);
      setOriginalCurve(responseCurve);
      setOriginalTheme(theme);
      setHasChanges(false);
      setStatusMessage('Saved successfully');
      setTimeout(() => setStatusMessage('No pending changes'), 2000);
    } catch {
      setStatusMessage('Error saving');
    } finally {
      setIsSaving(false);
    }
  }, [config, responseCurve, theme]);

  const handleResetOG = useCallback(() => {
    setConfig(OG_PRESET);
    setResponseCurve('power');
    setStatusMessage('Reset to OG preset');

    if (hasHostBridge()) {
      postHostMessage({ type: 'reset-og' });
    }
  }, []);

  const handleWindowAction = useCallback((action: WindowAction) => {
    if (!hasHostBridge()) {
      return;
    }

    postHostMessage({ type: 'window-action', action });
  }, []);

  return (
    <div className={`app ${theme === 'dark' ? 'grid-bg' : ''}`}>
      {/* Native Windows frame already provides window buttons in the EXE. */}
      <TitleBar onWindowAction={handleWindowAction} showWindowButtons={false} />

      <div className="app-body">
        <Sidebar
          currentView={currentView}
          setView={setCurrentView}
          hasChanges={hasChanges}
        />

        <main className="app-main">
          {currentView === 'tuning' && (
            <TuningView
              config={config}
              updateParameter={updateParameter}
              responseCurve={responseCurve}
              setResponseCurve={handleSetResponseCurve}
              theme={theme}
              setTheme={handleSetTheme}
              hasChanges={hasChanges}
              statusMessage={statusMessage}
              isSaving={isSaving}
              handleSave={handleSave}
              handleResetOG={handleResetOG}
            />
          )}
          {currentView === 'settings' && (
            <SettingsView
              autoSaveEnabled={autoSaveEnabled}
              onAutoSaveChange={handleSetAutoSave}
              minimizeToTrayEnabled={minimizeToTrayEnabled}
              onMinimizeToTrayChange={handleSetMinimizeToTray}
              globalHotkeysEnabled={globalHotkeysEnabled}
              onGlobalHotkeysChange={handleSetGlobalHotkeys}
              toggleHotkey={toggleHotkey}
              debugMode={debugMode}
              onDebugModeChange={handleSetDebugMode}
            />
          )}
          {currentView === 'about' && <AboutView />}
        </main>
      </div>
    </div>
  );
}

export default App;
