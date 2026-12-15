import {createRoot} from 'react-dom/client';
import {I18nProvider} from './i18n';
import {AiTranslationView} from './components/AiTranslationView';
import './theme.css';
import './drop';
createRoot(document.getElementById('root')!).render(<I18nProvider><AiTranslationView disabled={false}/></I18nProvider>);
