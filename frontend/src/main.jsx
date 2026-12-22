import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import './styles.css';

const emptyBooking = { vehicleId: '', customerName: '', phone: '', email: '', date: '', time: '', durationMinutes: '' };
const emptyFilter = { from: '', to: '', status: '', vehicleId: '' };
const emptyVehicle = { brand: '', model: '', code: '', year: new Date().getFullYear().toString(), isAvailable: true };

async function request(path, options = {}) {
  const response = await fetch('/api' + path, {
    ...options,
    headers: { ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...options.headers },
  });
  const data = await response.json().catch(() => null);
  if (!response.ok) {
    const details = data?.errors ? Object.values(data.errors).flat().join(' ') : '';
    throw new Error(details || data?.detail || data?.title || 'Não foi possível concluir (' + response.status + ').');
  }
  if (data === null) throw new Error('Resposta inválida da API.');
  return data;
}

const hour = minute => String(Math.floor(minute / 60)).padStart(2, '0') + ':' + String(minute % 60).padStart(2, '0');
const dateTime = (value, zone) => new Intl.DateTimeFormat('pt-BR', { timeZone: zone, dateStyle: 'short', timeStyle: 'short' }).format(new Date(value));
const time = (value, zone) => new Intl.DateTimeFormat('pt-BR', { timeZone: zone, hour: '2-digit', minute: '2-digit' }).format(new Date(value));
const vehicleLabel = v => v.brand + ' ' + v.model + ' · ' + v.code;
const days = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'];

function App() {
  const [dealerships, setDealerships] = useState([]);
  const [dealershipId, setDealershipId] = useState('');
  const [vehicles, setVehicles] = useState([]);
  const [appointments, setAppointments] = useState([]);
  const [form, setForm] = useState(emptyBooking);
  const [filters, setFilters] = useState(emptyFilter);
  const [vehicleForm, setVehicleForm] = useState(emptyVehicle);
  const [showVehicleForm, setShowVehicleForm] = useState(false);
  const [cancelTarget, setCancelTarget] = useState(null);
  const [reason, setReason] = useState('');
  const [initialLoading, setInitialLoading] = useState(true);
  const [vehicleLoading, setVehicleLoading] = useState(false);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [reload, setReload] = useState(0);

  const dealer = dealerships.find(d => d.id === dealershipId);
  const zone = dealer?.timeZoneId || 'America/Belem';
  const available = vehicles.filter(v => v.isAvailable);
  const active = appointments.filter(a => a.status === 'Scheduled').length;

  useEffect(() => {
    const controller = new AbortController();
    request('/dealerships', { signal: controller.signal }).then(data => {
      setDealerships(data);
      setDealershipId(data[0]?.id || '');
    }).catch(err => {
      if (err.name !== 'AbortError') setError(err.message);
    }).finally(() => {
      if (!controller.signal.aborted) setInitialLoading(false);
    });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!dealershipId) return;
    const controller = new AbortController();
    setVehicleLoading(true);
    request('/vehicles?dealershipId=' + encodeURIComponent(dealershipId), { signal: controller.signal })
      .then(setVehicles).catch(err => { if (err.name !== 'AbortError') setError(err.message); })
      .finally(() => { if (!controller.signal.aborted) setVehicleLoading(false); });
    return () => controller.abort();
  }, [dealershipId, reload]);

  useEffect(() => {
    if (!dealershipId) return;
    const controller = new AbortController();
    const params = new URLSearchParams({ dealershipId });
    for (const [key, value] of Object.entries(filters)) if (value) params.set(key, value);
    setLoading(true);
    request('/appointments?' + params.toString(), { signal: controller.signal })
      .then(setAppointments).catch(err => { if (err.name !== 'AbortError') { setAppointments([]); setError(err.message); } })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [dealershipId, filters, reload]);

  function selectDealer(id) {
    setDealershipId(id);
    setVehicles([]);
    setAppointments([]);
    setForm(emptyBooking);
    setFilters(emptyFilter);
    setCancelTarget(null);
    setShowVehicleForm(false);
    setError('');
    setMessage('');
  }

  function field(event) {
    const {name, value} = event.target;
    setForm(current => ({...current, [name]: value}));
  }

  function filter(event) {
    const {name, value} = event.target;
    setError('');
    setFilters(current => ({...current, [name]: value}));
  }

  async function create(event) {
    event.preventDefault();
    if (busy || !dealer) return;
    setBusy(true); setError(''); setMessage('');
    try {
      await request('/appointments', {
        method: 'POST',
        body: JSON.stringify({
          dealershipId, vehicleId: form.vehicleId, customerName: form.customerName,
          phone: form.phone || null, email: form.email || null,
          startLocal: form.date + 'T' + form.time + ':00',
          durationMinutes: Number(form.durationMinutes),
        }),
      });
      setForm(emptyBooking);
      setMessage('Test drive agendado com sucesso.');
      setReload(value => value + 1);
    } catch (err) { setError(err.message); }
    finally { setBusy(false); }
  }

  async function cancel(event) {
    event.preventDefault();
    if (busy || !cancelTarget) return;
    setBusy(true); setError(''); setMessage('');
    try {
      await request('/appointments/' + cancelTarget.id + '/cancel', {
        method: 'POST', body: JSON.stringify({ reason }),
      });
      setCancelTarget(null);
      setReason('');
      setMessage('Agendamento cancelado. O registro foi preservado no histórico.');
      setReload(value => value + 1);
    } catch (err) { setError(err.message); }
    finally { setBusy(false); }
  }

  async function createVehicle(event) {
    event.preventDefault();
    if (busy || !dealer) return;
    setBusy(true); setError(''); setMessage('');
    try {
      await request('/vehicles', { method: 'POST', body: JSON.stringify({
        ...vehicleForm, dealershipId, year: Number(vehicleForm.year),
      }) });
      setVehicleForm(emptyVehicle);
      setShowVehicleForm(false);
      setMessage('Veículo cadastrado.');
      setReload(value => value + 1);
    } catch (err) { setError(err.message); }
    finally { setBusy(false); }
  }

  function vehicleField(event) {
    const {name, value, checked, type} = event.target;
    setVehicleForm(current => ({...current, [name]: type === 'checkbox' ? checked : value}));
  }

  return <>
    <header className="topbar"><div className="brand"><div className="brand-mark" aria-hidden="true">T</div>Test Drive</div><a href="http://localhost:5080/swagger" target="_blank" rel="noreferrer">Swagger ↗</a></header>
    <main className="container">
      <div className="page-header">
        <div><h1>Agenda de test drives</h1><p>Consulte a disponibilidade e gerencie as reservas da concessionária.</p></div>
        <div className="store-selector"><label htmlFor="dealership">Concessionária</label>
          <select id="dealership" value={dealershipId} disabled={initialLoading || busy} onChange={e => selectDealer(e.target.value)}>
            <option value="">{initialLoading ? 'Carregando…' : 'Selecione a unidade'}</option>
            {dealerships.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        </div>
      </div>
      {error && <div className="alert error" role="alert"><strong>Não foi possível concluir.</strong> {error}<button type="button" onClick={() => setError('')} aria-label="Fechar mensagem">×</button></div>}
      {message && <div className="alert success" role="status">{message}<button type="button" onClick={() => setMessage('')} aria-label="Fechar mensagem">×</button></div>}
      <section className="metrics" aria-label="Resumo da unidade">
        <div><span>Veículos disponíveis</span><strong>{vehicleLoading ? '—' : available.length}</strong></div>
        <div><span>Agendados no filtro</span><strong>{loading ? '—' : active}</strong></div>
        <div><span>Funcionamento</span><strong>{dealer ? hour(dealer.opensAtMinute) + ' – ' + hour(dealer.closesAtMinute) : '—'}</strong><small>{dealer ? days.filter((_, index) => dealer.openDaysMask & (1 << index)).join(' · ') : ''}</small></div>
      </section>
      <div className="layout">
        <section className="panel table-panel">
          <div className="panel-header"><div><h2>Agendamentos</h2><p>{appointments.length} registro(s)</p></div><button className="secondary" type="button" disabled={!dealer || busy || loading} onClick={() => {setError(''); setReload(n => n + 1);}}>Atualizar</button></div>
          <div className="filters">
            <label>Data inicial<input type="date" name="from" value={filters.from} onChange={filter} /></label>
            <label>Data final<input type="date" name="to" value={filters.to} onChange={filter} /></label>
            <label>Status<select name="status" value={filters.status} onChange={filter}><option value="">Todos</option><option value="Scheduled">Agendado</option><option value="Cancelled">Cancelado</option></select></label>
            <label>Veículo<select name="vehicleId" value={filters.vehicleId} onChange={filter}><option value="">Todos</option>{vehicles.map(v => <option key={v.id} value={v.id}>{vehicleLabel(v)}</option>)}</select></label>
            <button type="button" className="text-button" onClick={() => {setError(''); setFilters(emptyFilter);}}>Limpar filtros</button>
          </div>
          <div className="table-wrap">
            <table><thead><tr><th>Test drive</th><th>Cliente</th><th>Horário</th><th>Status</th><th>Ações</th></tr></thead><tbody>
              {loading || initialLoading ? <tr><td colSpan="5" className="empty">Carregando agenda…</td></tr> : appointments.length === 0 ? <tr><td colSpan="5" className="empty">Nenhum agendamento encontrado.</td></tr> : appointments.map(a =>
                <tr key={a.id}><td><strong>{a.vehicleBrand} {a.vehicleModel}</strong><small>{a.vehicleCode}</small></td><td>{a.customerName}<small>{a.phone || a.email}</small></td>
                  <td>{dateTime(a.startAt, zone)}<small>Até {time(a.endAt, zone)} · {a.durationMinutes} min</small></td>
                  <td><span className={'stock ' + (a.status === 'Scheduled' ? 'available' : 'unavailable')}>{a.status === 'Scheduled' ? 'Agendado' : 'Cancelado'}</span>
                    {a.status === 'Cancelled' && <small title={a.cancellationReason}>{a.cancellationReason}<br />{dateTime(a.cancelledAt, zone)}</small>}</td>
                  <td>{a.status === 'Scheduled' && <button type="button" className="text-button danger" disabled={busy} onClick={() => {setCancelTarget(a); setReason(''); setError('');}}>Cancelar</button>}</td></tr>
              )}
            </tbody></table>
          </div>
        </section>
        <aside className="side">
          <section className="panel form-panel"><h2>Novo agendamento</h2>
            {dealer && <p>Antecedência: {dealer.minLeadMinutes} min · até {dealer.maxAdvanceDays} dias. Preparação: {dealer.preparationMinutes} min.</p>}
            <form onSubmit={create}>
              <fieldset disabled={!dealer || busy || vehicleLoading}>
                <label htmlFor="vehicle">Veículo disponível</label><select id="vehicle" name="vehicleId" required value={form.vehicleId} onChange={field}><option value="">Selecione o veículo</option>{available.map(v => <option key={v.id} value={v.id}>{vehicleLabel(v)}</option>)}</select>
                <label htmlFor="customer-name">Nome do cliente</label><input id="customer-name" name="customerName" required minLength="2" maxLength="150" value={form.customerName} onChange={field} placeholder="Nome completo" />
                <label htmlFor="phone">Telefone</label><input id="phone" name="phone" type="tel" maxLength="80" value={form.phone} onChange={field} placeholder="(91) 99999-9999" />
                <label htmlFor="email">E-mail</label><input id="email" name="email" type="email" maxLength="254" value={form.email} onChange={field} placeholder="cliente@exemplo.com" /><small>Informe pelo menos um meio de contato.</small>
                <div className="pair"><label>Data<input name="date" type="date" required value={form.date} onChange={field} /></label><label>Horário<input name="time" type="time" required value={form.time} onChange={field} /></label></div>
                <label htmlFor="duration">Duração (min)</label><input id="duration" name="durationMinutes" type="number" required min={dealer?.minDurationMinutes ?? 1} max={dealer?.maxDurationMinutes ?? 1440} step="1" value={form.durationMinutes} onChange={field} placeholder={dealer?.minDurationMinutes + '–' + dealer?.maxDurationMinutes} />
                <small>Horário local da concessionária ({zone}).</small>
                <button type="submit" className="primary">{busy ? 'Processando…' : 'Confirmar agendamento'}</button>
              </fieldset>
            </form>
          </section>
          <section className="panel form-panel"><div className="panel-title"><h2>Veículos</h2><button type="button" className="text-button" disabled={!dealer || busy} onClick={() => setShowVehicleForm(v => !v)}>{showVehicleForm ? 'Fechar' : '+ Cadastrar'}</button></div>
            {vehicleLoading ? <p>Carregando veículos…</p> : vehicles.length === 0 ? <p>Nenhum veículo cadastrado.</p> : <ul className="vehicles">{vehicles.map(v => <li key={v.id}><div><strong>{v.brand} {v.model}</strong><small>{v.year} · {v.code}</small></div><span className={'stock ' + (v.isAvailable ? 'available' : 'unavailable')}>{v.isAvailable ? 'Disponível' : 'Indisponível'}</span></li>)}</ul>}
            {showVehicleForm && <form onSubmit={createVehicle}><fieldset disabled={busy}><label>Marca<input name="brand" required minLength="2" maxLength="80" value={vehicleForm.brand} onChange={vehicleField} /></label><label>Modelo<input name="model" required maxLength="100" value={vehicleForm.model} onChange={vehicleField}/></label><div className="pair"><label>Ano<input name="year" type="number" required min="1886" max="2100" value={vehicleForm.year} onChange={vehicleField} /></label><label>Placa/código<input name="code" required maxLength="30" value={vehicleForm.code} onChange={vehicleField} /></label></div><label className="check"><input name="isAvailable" type="checkbox" checked={vehicleForm.isAvailable} onChange={vehicleField} /> Disponível para test drive</label><button className="primary" type="submit">Salvar veículo</button></fieldset></form>}
          </section>
        </aside>
      </div>
      {cancelTarget && <div className="dialog-backdrop"><section role="dialog" aria-modal="true" aria-labelledby="cancel-heading" className="panel dialog"><h2 id="cancel-heading">Cancelar test drive</h2><p>{cancelTarget.vehicleBrand} {cancelTarget.vehicleModel} · {dateTime(cancelTarget.startAt, zone)}</p><p>Cancelamento direto até {dealer?.minCancelMinutes} minutos antes do início.</p>
        {error && <div className="alert error" role="alert">{error}</div>}
        <form onSubmit={cancel}><label htmlFor="cancel-reason">Motivo do cancelamento</label><textarea id="cancel-reason" required maxLength="500" rows="4" autoFocus value={reason} onChange={e => setReason(e.target.value)} disabled={busy} /><div className="dialog-actions"><button type="button" disabled={busy} className="secondary" onClick={() => {setCancelTarget(null);setError('');}}>Voltar</button><button type="submit" disabled={busy} className="primary cancel-button">Confirmar cancelamento</button></div></form>
      </section></div>}
    </main>
  </>;
}

createRoot(document.getElementById('root')).render(<React.StrictMode><App /></React.StrictMode>);
