import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { LanguageProvider } from '../src/i18n';
import '../src/styles.css';
import { Landing } from './Landing';
import './site.css';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <LanguageProvider>
      <Landing />
    </LanguageProvider>
  </StrictMode>,
);
